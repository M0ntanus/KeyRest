using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

// Four fixed commands. No device enumeration, input payload or keyboard state
// ever crosses this interface. Match driver/Gate.h and driver/KeyRestFilter.c.
internal static class Protocol {
    internal const uint Version=0x4B520001;
    internal const uint Arm=0x8E40A040, Renew=0x8E40A044, Release=0x8E40A048, Probe=0x8E40A04C;
    internal const int PollMs=400;
}
internal enum Problem { None, Missing, Permission, Mismatch, NotReady, Desktop, Held, Disconnected }

internal interface IKeyboardPort : IDisposable {
    Problem Open();
    bool Command(uint code);
}

internal sealed class KeyboardPort : IKeyboardPort {
    const string Link=@"\\.\Global\KeyRestKeyboard";
    SafeFileHandle file;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,
        uint disposition,uint attributes,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle handle,uint code,IntPtr input,uint size,
        out uint reply,uint capacity,out uint bytes,IntPtr overlapped);
    public Problem Open(){
        file=CreateFile(Link,0x40000000,0,IntPtr.Zero,3,0,IntPtr.Zero);
        if(!file.IsInvalid)return Problem.None;
        int error=Marshal.GetLastWin32Error();
        if(error==5)return Problem.Permission;
        return error==2 || error==3 ? Problem.Missing : Problem.NotReady;
    }
    public bool Command(uint code){
        uint reply,bytes;
        return file!=null && !file.IsClosed && !file.IsInvalid &&
            DeviceIoControl(file,code,IntPtr.Zero,0,out reply,sizeof(uint),out bytes,IntPtr.Zero)
            && bytes==sizeof(uint) && reply==Protocol.Version;
    }
    public void Dispose(){if(file!=null)file.Dispose();file=null;}
}

// Only renew for a local interactive session on the default input desktop.
// Never attempt to operate the secure desktop, login screen or remote sessions.
internal static class LocalSession {
    [DllImport("kernel32.dll")] static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool GetUserObjectInformation(IntPtr obj,int index,StringBuilder data,int bytes,out int needed);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int metric);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    static readonly int session=Session();
    static int Session(){using(var p=Process.GetCurrentProcess())return p.SessionId;}
    internal static bool Available(){
        if(session<=0 || (uint)session!=WTSGetActiveConsoleSessionId() || GetSystemMetrics(19)==0)return false;
        IntPtr desktop=OpenInputDesktop(0,false,0x0001|0x0100);
        if(desktop==IntPtr.Zero)return false;
        try{
            var name=new StringBuilder(64);int needed;
            return GetUserObjectInformation(desktop,2,name,name.Capacity*2,out needed)
                && String.Equals(name.ToString(),"Default",StringComparison.OrdinalIgnoreCase);
        }finally{CloseDesktop(desktop);}
    }
    internal static bool HandsOff(){
        // One transition check, no polling while typing. Never swallow an
        // already-held modifier's release by deliberately starting mid-chord.
        for(int k=8;k<255;k++)if(GetAsyncKeyState(k)<0)return false;
        return true;
    }
}

internal sealed class DriverLock : IDisposable {
    readonly Func<IKeyboardPort> create;
    readonly Func<bool> safe,free;
    IKeyboardPort port;
    internal bool Active {get{return port!=null;}}
    internal DriverLock(Func<IKeyboardPort> factory,Func<bool> allowed,Func<bool> ready){
        create=factory;safe=allowed;free=ready;
    }
    internal Problem Start(){
        if(Active)return Problem.None;
        if(!safe())return Problem.Desktop;
        if(!free())return Problem.Held;
        IKeyboardPort pending=create();
        bool sent=false;
        try {
            Problem problem=pending.Open();
            if(problem!=Problem.None)return problem;
            if(!pending.Command(Protocol.Probe))return Problem.Mismatch;
            if(!safe())return Problem.Desktop;
            if(!free())return Problem.Held;
            sent=true;
            if(!pending.Command(Protocol.Arm))return Problem.NotReady;
            if(!free())return Problem.Held;
            port=pending;pending=null;
            return Problem.None;
        }finally{
            if(pending!=null)Close(pending,sent);
        }
    }
    internal Problem Refresh(){
        if(!Active)return Problem.None;
        Problem error=!safe()?Problem.Desktop:
            (port.Command(Protocol.Renew)?Problem.None:Problem.Disconnected);
        if(error!=Problem.None)Dispose();
        return error;
    }
    static void Close(IKeyboardPort instance,bool release){
        try{if(release)instance.Command(Protocol.Release);}
        finally{instance.Dispose();}
    }
    public void Dispose(){
        var old=port;port=null;
        if(old!=null)Close(old,true);
    }
}
