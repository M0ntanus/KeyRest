#if KEYREST_TEST
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Checks {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}

    [DllImport("KeyRestTests.dll")] static extern int VerifyGate();
    [DllImport("KeyRestTests.dll")] static extern void SimOpen(uint count);
    [DllImport("KeyRestTests.dll")] static extern void SimAdvance(uint milliseconds);
    [DllImport("KeyRestTests.dll")] static extern uint SimCommand(uint code);
    [DllImport("KeyRestTests.dll")] static extern int SimActive();
    [DllImport("KeyRestTests.dll")] static extern void SimClose();
    static bool Active(){return SimActive()!=0;}

    sealed class Fixture : IKeyboardPort {
        internal bool safe=true, free=true, unavailable, stale, ignoreRelease, closed;
        internal uint devices=3;
        internal int opened,closes,arms,commands,readyCalls;
        internal int dropOnCheck;
        internal DriverLock Lock(){
            return new DriverLock(()=>this,()=>safe,()=>free&&++readyCalls!=dropOnCheck);
        }
        public Problem Open(){
            opened++;
            closed=false;
            if(unavailable)return Problem.Missing;
            SimOpen(devices);
            return Problem.None;
        }
        public bool Command(uint code){
            Check(!closed,"command after close");
            commands++;
            if(code==Protocol.Arm)arms++;
            if(code==Protocol.Release&&ignoreRelease)return false;
            return SimCommand(code)==Protocol.Version&&!stale;
        }
        public void Dispose(){SimClose();closed=true;closes++;}
    }

    static void CheckClient(){
        int line=VerifyGate();
        Check(line==0,"native gate check failed at line "+line);
        var test=new Fixture();
        var keyboard=test.Lock();
        test.safe=false;
        Check(keyboard.Start()==Problem.Desktop&&test.opened==0&&!Active(),"session guard");
        test.safe=true;test.free=false;
        Check(keyboard.Start()==Problem.Held&&test.opened==0,"pre-held key");
        test.free=true;test.unavailable=true;
        Check(keyboard.Start()==Problem.Missing&&test.closed&&test.arms==0,"driver missing");
        test.unavailable=false;test.stale=true;
        Check(keyboard.Start()==Problem.Mismatch&&test.arms==0&&test.closed,"version before arm");
        test.stale=false;test.devices=0;
        Check(keyboard.Start()==Problem.NotReady&&!Active()&&test.closed,"zero keyboards");
        test.devices=4;
        Check(keyboard.Start()==Problem.None&&keyboard.Active&&Active(),"single click arms shared gate");
        int count=test.arms;
        Check(keyboard.Start()==Problem.None&&test.arms==count,"no double arm");
        Check(SimCommand(0)==0&&SimCommand(0xffffffff)==0&&Active(),"unexpected command");
        for(int i=0;i<10000;i++){
            SimAdvance(Protocol.PollMs);
            Check(keyboard.Refresh()==Problem.None&&Active(),"continuous renewal");
        }
        SimAdvance(1999);
        Check(Active(),"within lease");
        SimAdvance(1);
        Check(!Active()&&keyboard.Refresh()==Problem.Disconnected&&!keyboard.Active,"expired gate");
        Check(!Active()&&test.closed&&test.arms==count,"late timer cannot rearm");
        Check(keyboard.Start()==Problem.None&&Active(),"new explicit click");
        test.safe=false;
        Check(keyboard.Refresh()==Problem.Desktop&&!Active()&&!keyboard.Active,"left input desktop");
        test.safe=true;test.ignoreRelease=true;
        Check(keyboard.Start()==Problem.None&&Active(),"cleanup test");
        keyboard.Dispose();keyboard.Dispose();
        Check(test.closes==test.opened&&!Active(),"file cleanup covers failed release");
        foreach(int race in new[]{2,3}){
            test=new Fixture{dropOnCheck=race};keyboard=test.Lock();
            Check(keyboard.Start()==Problem.Held&&!keyboard.Active&&!Active()&&test.closed,"key held during transition");
        }
    }

    static void CheckStartup(ApplicationContext app,NotifyIcon tray){
        var form=(Form)typeof(KeyRest).GetField("popup",Private).GetValue(app);
        var type=form.GetType();
        var store=(LoginStartup)type.GetField("startup",Private).GetValue(form);
        string folder=(string)typeof(LoginStartup).GetField("folder",Private).GetValue(store);
        string exe=Application.ExecutablePath;
        var menu=typeof(NotifyIcon).GetMethod("OnMouseClick",Private);
        var mouse=type.GetMethod("OnMouseUp",Private);
        float dpi=(float)type.GetField("scale",Private).GetValue(form);
        Action open=()=>menu.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Right,1,0,0,0)});
        Action toggle=()=>mouse.Invoke(form,new object[]{new MouseEventArgs(MouseButtons.Left,1,(int)(244*dpi),(int)(160*dpi),0)});
        Func<bool> state=()=>(bool)type.GetField("autoStart",Private).GetValue(form);
        Check(!System.IO.Directory.Exists(folder),"isolated startup fixture");
        open();Check(!state(),"default off");
        toggle();Check(state()&&!Active(),"enable without locking");
        var fresh=new LoginStartup(folder,exe);
        Check(fresh.ReadOrSet(null),"restart retains status");
        string link=System.IO.Path.Combine(folder,"KeyRest.lnk");
        string old=System.IO.Path.Combine(folder,"键盘休息.lnk");
        System.IO.File.Move(link,old);
        open();Check(state(),"legacy name");
        Check(fresh.ReadOrSet(true)&&System.IO.Directory.GetFiles(folder).Length==1,"no duplicates");
        var other=new LoginStartup(folder,System.IO.Path.Combine(Environment.SystemDirectory,"notepad.exe"));
        Check(other.ReadOrSet(true),"unrelated shortcut");
        toggle();Check(!state()&&!fresh.ReadOrSet(null)&&other.ReadOrSet(null),"only own removed");
        bool collision=false;
        try{fresh.ReadOrSet(true);}catch(System.IO.IOException){collision=true;}
        Check(collision&&other.ReadOrSet(null),"preserve colliding shortcut");
        other.ReadOrSet(false);
        menu.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
        open();toggle();Check(state()&&Active(),"enable while locked");
        toggle();Check(!state()&&Active(),"disable while locked");
        menu.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
        System.IO.Directory.Delete(folder);
    }
    [STAThread] static void Main(string[] args){
        KeyRest.Chinese=args.Length>0&&args[0]=="zh";
        CheckClient();
        var t=typeof(KeyRest);
        var test=new Fixture();
        var lockState=test.Lock();
        var app=new KeyRest(lockState);
        var tray=(NotifyIcon)t.GetField("tray",Private).GetValue(app);
        var timer=(Timer)t.GetField("watch",Private).GetValue(app);
        var form=(Form)t.GetField("popup",Private).GetValue(app);
        var handle=form.Handle;
        var click=typeof(NotifyIcon).GetMethod("OnMouseClick",Private);
        Action left=()=>click.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
        Action right=()=>click.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Right,1,0,0,0)});
        Action poll=()=>t.GetMethod("CheckLock",Private).Invoke(app,null);
        Check(!Active()&&!timer.Enabled&&test.opened==0,"start unlocked");
        CheckStartup(app,tray);
        for(int i=0;i<15;i++){
            left();right();
            Check(Active()&&timer.Enabled&&tray.Text.Contains(KeyRest.L("已锁定","Locked")),"red only after acknowledgement");
            SimAdvance(Protocol.PollMs);poll();right();
            Check(Active()&&timer.Enabled,"right click never unlocks");
            left();
            Check(!Active()&&!timer.Enabled&&tray.Text.Contains(KeyRest.L("未锁定","Unlocked")),"green after unlock");
        }
        test.unavailable=true;left();
        Check(!Active()&&!timer.Enabled&&!lockState.Active,"no false red on start failure");
        test.unavailable=false;left();
        SimAdvance(2001);poll();
        Check(!Active()&&!timer.Enabled&&!lockState.Active,"automatic return to green");
        left();
        t.GetMethod("ReleaseForSession",Private).Invoke(app,null);
        Check(!Active()&&!timer.Enabled,"release on session change");
        left();app.ExitThread();
        Check(!Active()&&test.closes==test.opened,"exit releases lock");
        Console.WriteLine("PASS {0} checks ({1}), including simulated 24h and tray lifecycle",checks,KeyRest.Chinese?"zh":"en");
    }
}
#endif
