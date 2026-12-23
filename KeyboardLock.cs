using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Only remember keys already held when the user clicked Lock. No character
// translation, sequence history, device IDs or on-disk input data.
internal sealed class KeyPolicy {
    readonly bool[] held = new bool[256];
    internal void Begin(Func<int,bool> down) {
        Array.Clear(held,0,held.Length);
        for(int k=8;k<255;k++) held[k]=down(k);
    }
    internal bool Block(int message,int vk) {
        switch(message) {
            case 0x100: case 0x104: return true; // normal and system key-down
            case 0x101: case 0x105:
                if((uint)vk < 256 && held[vk]) {
                    held[vk]=false; // a key pressed before locking must still release
                    return false;
                }
                return true;
            default: return false;
        }
    }
}

// A responsive tray renews this continuously. The independent hook thread
// can stop even if the UI's message loop has stalled. No per-key deadline.
internal sealed class LockHealth {
    internal const int IntervalMs=750,TimeoutMs=6000,StartupMs=12000;
    static readonly long ticksPerMs=Math.Max(1L,System.Diagnostics.Stopwatch.Frequency/1000);
    static long Monotonic(){return System.Diagnostics.Stopwatch.GetTimestamp()/ticksPerMs;}
    readonly Func<long> now;
    long until;
    internal LockHealth():this(Monotonic){}
    internal LockHealth(Func<long> clock){now=clock;until=now()+StartupMs;}
    internal bool Live {get{return now()<Interlocked.Read(ref until);}}
    internal bool Renew(){
        long stamp=now();
        if(stamp>=Interlocked.Read(ref until))return false;
        Interlocked.Exchange(ref until,stamp+TimeoutMs);
        return true;
    }
}

// Keep the callback separate from tray painting and hotkey-provider discovery.
internal sealed class KeyboardLock : IDisposable {
    delegate IntPtr Callback(int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,Callback cb,IntPtr module,uint tid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    readonly KeyPolicy policy=new KeyPolicy();
    readonly Callback callback;
    readonly ManualResetEvent ready=new ManualResetEvent(false);
    readonly Thread thread;
    readonly EventWaitHandle gate;
    Control dispatcher;
    volatile bool active;
    readonly LockHealth health;
    public bool Active {get{return active && health.Live;}}
    internal bool Renew(){return active && health.Renew();}
    internal KeyboardLock(EventWaitHandle signal):this(signal,new LockHealth()){}
    internal KeyboardLock(EventWaitHandle signal,LockHealth monitor) {
        health=monitor;gate=signal;callback=Filter;
        thread=new Thread(Loop){IsBackground=true,Name="KeyRest input"};
        thread.SetApartmentState(ApartmentState.STA);
    }
    internal bool Start(){
        thread.Start();ready.WaitOne();return active;
    }
    IntPtr Filter(int code,IntPtr msg,IntPtr data) {
#if !KEYREST_TEST
        if(code==0 && data!=IntPtr.Zero && Active && policy.Block((int)msg,Marshal.ReadInt32(data)))return new IntPtr(1);
#endif
        return CallNextHookEx(IntPtr.Zero,code,msg,data);
    }
    void Loop(){
        IntPtr hook=IntPtr.Zero;
        try {
            dispatcher=new Control();dispatcher.CreateControl();
            IntPtr window=dispatcher.Handle;
            policy.Begin(k=>GetAsyncKeyState(k)<0);
            hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            if(hook==IntPtr.Zero)return;
            using(var watchdog=new System.Windows.Forms.Timer{Interval=500}){
                watchdog.Tick+=delegate{if(!health.Live)Application.ExitThread();};
                watchdog.Start();
                if(!health.Live)return;
                gate.Set();active=true;ready.Set();
                Application.Run();
            }
        } catch(Exception) { /* always release input on startup or pump failure */ }
        finally {
            if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
            gate.Reset();active=false;ready.Set();
            if(dispatcher!=null)dispatcher.Dispose();
        }
    }
    public void Dispose(){
        if(active){
            try{dispatcher.BeginInvoke(new Action(Application.ExitThread));}
            catch(InvalidOperationException){} // message loop already ended
        }
        thread.Join();ready.Dispose();
    }
}

