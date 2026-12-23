#if KEYREST_TEST
using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
class Checks {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static int count;
    static void Check(bool ok,string msg){count++;if(!ok)throw new Exception(msg);}
    class Fake : IDevices {
        internal readonly System.Collections.Generic.List<Collection> rows=new System.Collections.Generic.List<Collection>();
        internal int changes,failRestore;
        internal bool denyMedia;
        public System.Collections.Generic.List<Collection> Read(){return rows;}
        public int Status(Collection c){return c.State;}
        public bool Change(Collection c,bool disable){
            if(c.Kind!=Purpose.Flight && c.Kind!=Purpose.Media)throw new Exception("unsafe target");
            if(disable&&denyMedia&&c.Kind==Purpose.Media)return false;
            if(!disable&&failRestore-->0)return false;
            changes++;c.State=disable?22:0;return true;
        }
        internal Collection Add(Purpose kind,string parent,int state=0){
            var row=new Collection{Kind=kind,Parent=parent,State=state};
            rows.Add(row);return row;
        }
    }
    sealed class FilterFixture:IFilterSettings {
        internal FilterOptions value=new FilterOptions{Size=24,Flags=126,Wait=1000,Delay=1000,Repeat=500};
        internal int readsToFail,writesToFail,writes;
        internal bool returnFailureAfterWrite;
        public bool Read(out FilterOptions state){state=value;return readsToFail--<=0;}
        public bool Set(FilterOptions next){
            writes++;
            if(writesToFail-->0)return false;
            value=next;
            if(!returnFailureAfterWrite)return true;
            returnFailureAfterWrite=false;
            return false;
        }
    }
    static void CheckHealth(){
        long now=0;
        var life=new LockHealth(()=>Interlocked.Read(ref now));
        Check(life.Live&&life.Renew(),"start responsive");
        for(int i=0;i<115200;i++){
            Interlocked.Add(ref now,LockHealth.IntervalMs);
            if(!life.Renew()||!life.Live)throw new Exception("unexpected expiry");
        }
        Check(now==86400000L&&life.Live,"24h of tray heartbeats");
        Interlocked.Add(ref now,LockHealth.TimeoutMs-1);
        Check(life.Live,"before timeout");
        Interlocked.Increment(ref now);
        Check(!life.Live&&!life.Renew()&&!life.Live,"late refresh cannot relock");
        Check(HidGuard.ReadSignal(()=>".",2000)==".","pipe message");
        Check(HidGuard.ReadSignal(()=>null,2000)==null,"pipe EOF");
        using(var resumed=new ManualResetEvent(false))
        using(var done=new ManualResetEvent(false)){
            string s=HidGuard.ReadSignal(()=>{resumed.WaitOne();done.Set();return ".";},100);
            resumed.Set();Check(done.WaitOne(2500)&&s==null,"stalled parent");
        }

        // Keep the real test hook in pass-through mode while simulating loss of the UI.
        now=0;
        using(var signal=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var keyboard=new KeyboardLock(signal,new LockHealth(()=>Interlocked.Read(ref now)))){
            Check(keyboard.Start()&&keyboard.Renew()&&signal.WaitOne(0),"hook watchdog started");
            Interlocked.Exchange(ref now,LockHealth.TimeoutMs+1);
            Check(!keyboard.Active&&!keyboard.Renew(),"input resumes even before the watchdog tick");
            Check(SpinWait.SpinUntil(()=>!signal.WaitOne(0),3000),"hook thread releases bridge on UI timeout");
        }
    }
    static void CheckFilter(){
        var db=new FilterFixture();
        FilterOptions before=db.value;
        var a=new InputFilter(db);var b=new InputFilter(db);
        Check(System.Runtime.InteropServices.Marshal.SizeOf(typeof(FilterOptions))==24,"FILTERKEYS layout");
        Check(a.Signature=="24/126/1000/1000/500/0" && a.Eligible,"captured settings");
        Check(FilterOptions.ForLock.Signature=="24/3/20000/0/0/0","SlowKeys, no repeat or shift hotkey");
        Check(!b.PrepareBackup("skip")&&!b.PrepareBackup("24/2/0/0/0/0"),"reject stale snapshot");
        Check(b.PrepareBackup(a.Signature)&&db.writes==0,"ready before first change");
        Check(a.Apply()&&a.Active&&b.Active,"shared live state");
        Check(b.Restore()&&!a.Active&&a.Restore()&&db.value.Same(before)&&db.writes==2,"parent lost");
        a=new InputFilter(db);b=new InputFilter(db);
        Check(b.PrepareBackup(a.Signature)&&a.Apply(),"second lock");
        db.writesToFail=1;db.readsToFail=1;
        Check(a.Restore()&&b.Restore()&&db.value.Same(before)&&db.writes==5,"worker lost and transient failure");
        foreach(uint flags in new uint[]{0,1,3,127}){
            db.value.Flags=flags;a=new InputFilter(db);
            Check(!a.Eligible&&!a.Apply()&&!a.Active&&a.Restore()&&db.writes==5,"preserve existing filter or unavailable feature");
        }
        db.value=before;db.readsToFail=1;a=new InputFilter(db);
        Check(!a.Eligible&&!a.Apply()&&db.writes==5,"no snapshot, no write");
        a=new InputFilter(db);db.value.Delay=800;
        Check(!a.Apply()&&db.writes==5,"changed between prepare and apply");
        db.value=before;a=new InputFilter(db);b=new InputFilter(db);
        Check(b.PrepareBackup(a.Signature)&&a.Apply(),"external change setup");
        db.value.Wait=600;
        Check(!a.Active&&a.Restore()&&b.Restore()&&db.value.Wait==600&&db.writes==6,"preserve external changes");
        db.value=before;a=new InputFilter(db);db.writesToFail=1;
        Check(!a.Apply()&&!a.Active&&a.Restore()&&db.value.Same(before),"permission denied");
        db.returnFailureAfterWrite=true;a=new InputFilter(db);
        Check(!a.Apply()&&!a.Active&&db.value.Same(before),"rollback if write reports failure");
        db.value=new FilterOptions{Size=24,Flags=2,Bounce=500};
        before=db.value;
        for(int i=0;i<10;i++){
            a=new InputFilter(db);b=new InputFilter(db);
            Check(b.PrepareBackup(a.Signature)&&a.Apply()&&a.Active,"repeat lock");
            Check(a.Restore()&&a.Restore()&&b.Restore()&&db.value.Same(before),"exact bounce settings on unlock");
        }
    }
    static void CheckChordMessages(){
        var p=new KeyPolicy();
        foreach(int win in new[]{0x5B,0x5C}){
            foreach(int key in new[]{0x47,0x42,0x52,0x2C,0x4D,0x54,0x57,0x4B}){
                p.Begin(k=>false);
                Check(p.Block(0x100,win)&&p.Block(0x104,0xA4)&&p.Block(0x104,key)&&
                    p.Block(0x104,key)&&p.Block(0x105,key)&&p.Block(0x105,0xA4)&&p.Block(0x101,win),"Win+Alt message sequence");
                p.Begin(k=>false);
                Check(p.Block(0x100,win)&&p.Block(0x100,key)&&p.Block(0x101,key)&&p.Block(0x101,win),"Win message sequence");
            }
        }
    }
    static void CheckCollections(){
        string prefix="HID_DEVICE_UP:";
        string[] usages={"0001_U:0006","0001_U:000C","000C_U:0001","0001_U:0080","FF00_U:0001","0001_U:0002","000D_U:0005","0001_U:0001","000D_U:0004"};
        Purpose[] expected={Purpose.Keyboard,Purpose.Flight,Purpose.Media,Purpose.Power,Purpose.Vendor,Purpose.Other,Purpose.Other,Purpose.Other,Purpose.Other};
        for(int i=0;i<usages.Length;i++)Check(Collection.Classify(new[]{prefix+usages[i]})==expected[i],"class");
        Check(Collection.Classify(new[]{prefix+usages[1],prefix+usages[3]})==Purpose.Other,"ambiguous usage");
        var db=new Fake();
        db.Add(Purpose.Media,"headset");db.Add(Purpose.Flight,"radio");
        db.Add(Purpose.Keyboard,"dock");db.Add(Purpose.Keyboard,"dock");db.Add(Purpose.Media,"dock");
        db.Add(Purpose.Keyboard,"disabled",22);db.Add(Purpose.Flight,"disabled");
        db.Add(Purpose.Keyboard,"dual");db.Add(Purpose.Media,"dual");db.Add(Purpose.Media,"dual");
        db.Add(Purpose.Keyboard,"a");db.Add(Purpose.Vendor,"a");db.Add(Purpose.Power,"a");
        var old=db.Add(Purpose.Flight,"a",22);db.Add(Purpose.Other,"a");
        var lease=new Lease(db);
        Check(lease.Acquire()=="0,0,0"&&lease.Release()&&db.changes==0,"no unsafe changes");
        var media=db.Add(Purpose.Media,"a");
        db.Add(Purpose.Keyboard,"b");
        var flight=db.Add(Purpose.Flight,"b");
        Check(lease.Acquire()=="1,1,0"&&media.State==22&&flight.State==22,"cross-brand selection");
        db.failRestore=1;
        Check(lease.Release()&&flight.State==0&&media.State==0&&old.State==22&&db.changes==4,"retry restore");
        Check(lease.Acquire(true)=="0,1,0"&&flight.State==0&&lease.Release(),"external flight owner");
        db.denyMedia=true;
        Check(lease.Acquire()=="1,0,1"&&media.State==0,"partial failure");
        Check(lease.Release()&&lease.Release()&&db.changes==8,"idempotent restoration");
    }
    static void CheckStartup(ApplicationContext app,NotifyIcon tray,EventWaitHandle signal){
        var form=(Form)typeof(KeyRest).GetField("popup",Private).GetValue(app);
        var type=form.GetType();
        var store=(LoginStartup)type.GetField("startup",Private).GetValue(form);
        string folder=(string)typeof(LoginStartup).GetField("folder",Private).GetValue(store);
        string exe=Application.ExecutablePath;
        var menu=typeof(NotifyIcon).GetMethod("OnMouseClick",Private);
        var mouse=type.GetMethod("OnMouseUp",Private);
        var scale=type.GetField("scale",Private);
        float dpi=(float)scale.GetValue(form);
        var hit=type.GetMethod("Hit",Private);
        foreach(float factor in new[]{1f,1.25f,1.5f,1.75f,2f}){
            scale.SetValue(form,factor);
            Func<int,int,int> region=(x,y)=>(int)hit.Invoke(form,new object[]{
                new MouseEventArgs(MouseButtons.Left,1,(int)(x*factor),(int)(y*factor),0)});
            Check(region(80,40)==0&&region(4,155)==0,"inert header and margins");
            Check(region(142,105)==1&&region(142,130)==0,"lock target and gap");
            Check(region(90,155)==3&&region(242,155)==3,"startup row and switch");
            Check(region(69,199)==2&&region(80,221)==0,"exit and border");
        }
        scale.SetValue(form,dpi);
        Action open=()=>menu.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Right,1,0,0,0)});
        Action toggle=()=>mouse.Invoke(form,new object[]{new MouseEventArgs(MouseButtons.Left,1,(int)(244*dpi),(int)(160*dpi),0)});
        Func<bool> state=()=>(bool)type.GetField("autoStart",Private).GetValue(form);
        Check(!System.IO.Directory.Exists(folder),"isolated startup fixture");
        open();Check(!state(),"default off");
        toggle();Check(state()&&!signal.WaitOne(0),"enable without locking");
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
        open();toggle();Check(state()&&signal.WaitOne(0),"enable while locked");
        toggle();Check(!state()&&signal.WaitOne(0),"disable while locked");
        menu.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
        System.IO.Directory.Delete(folder);
    }
    [STAThread] static void Main(string[] args){ KeyRest.Chinese=args.Length>0 && args[0]=="zh";
        CheckHealth();CheckCollections();CheckFilter();CheckChordMessages();var policy=new KeyPolicy();
        for(int vk=8;vk<255;vk++){
            foreach(int down in new[]{256,260}){
                policy.Begin(k=>false);
                Check(policy.Block(down,vk)&&policy.Block(down,vk)&&policy.Block(down+1,vk),"down/repeat/up");
                policy.Begin(k=>k==vk);
                Check(policy.Block(down,vk)&&!policy.Block(down+1,vk)&&policy.Block(down+1,vk),"held during lock");
            }
        }
        Check(!policy.Block(0x200,1),"mouse");
        var t=typeof(KeyRest);
        var app=(ApplicationContext)Activator.CreateInstance(t,true);
        var tray=(NotifyIcon)t.GetField("tray",Private).GetValue(app);
        var signal=(EventWaitHandle)t.GetField("gate",Private).GetValue(app);
        var click=typeof(NotifyIcon).GetMethod("OnMouseClick",Private);
        Check(tray.Text.Contains("Windows"),"standalone");
        CheckStartup(app,tray,signal);
        using(var marker=new EventWaitHandle(true,EventResetMode.ManualReset,@"Local\KeyRest.UI.Test.GHelper.1")){
            for(int i=0;i<5;i++){
                bool locked=false;
                foreach(var b in new[]{MouseButtons.Right,MouseButtons.Left,MouseButtons.Right,MouseButtons.Left}){
                    click.Invoke(tray,new object[]{new MouseEventArgs(b,1,0,0,0)});
                    if(b==MouseButtons.Left)locked=!locked;
                    Check(signal.WaitOne(0)==locked,"bridge signal");
                    Check(tray.Text.Contains(locked?KeyRest.L("已锁定","Locked"):KeyRest.L("未锁定","Unlocked")),"tray");
                    if(b==MouseButtons.Left)Check(tray.Text.Contains("ASUS"),"hotplug");
                    if(locked){
                        Check(tray.Text.Contains(KeyRest.L("基础拦截","Basic")),"no false filter status");
                        t.GetMethod("CheckLock",Private).Invoke(app,null);
                        Check(signal.WaitOne(0),"tray refresh while locked");
                    }
                    Check(((System.Windows.Forms.Timer)t.GetField("watch",Private).GetValue(app)).Enabled==locked,"monitor lifetime");
                }
            }
            click.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
            var popup=(Form)t.GetField("popup",Private).GetValue(app);
            var window=popup.Handle;
            t.GetMethod("ReleaseForSession",Private).Invoke(app,null);
            Check(!signal.WaitOne(0),"session release");
            click.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
            using(var handle=EventWaitHandle.OpenExisting(@"Local\KeyRest.UI.Test.Lock.1")){
                app.ExitThread();Check(!handle.WaitOne(0),"exit releases gate");
            }
        }
        Console.WriteLine("PASS "+count+" checks, native hook lifecycle (test callback passes through)");
    }
}
#endif
