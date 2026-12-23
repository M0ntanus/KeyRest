using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Security.AccessControl;

[assembly:System.Reflection.AssemblyProduct("KeyRest")]
[assembly:System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.3.0.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.3.0")]

class KeyRest : ApplicationContext {
    internal static bool Chinese = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
    internal static string L(string zh,string en){return Chinese?zh:en;}
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
#if KEYREST_TEST
    const string GateName=@"Local\KeyRest.UI.Test.Lock.1", BridgeName=@"Local\KeyRest.UI.Test.GHelper.1";
#else
    const string GateName=@"Local\KeyRest.Lock.1", BridgeName=@"Local\KeyRest.GHelper.1";
#endif
    readonly EventWaitHandle gate = new EventWaitHandle(false,EventResetMode.ManualReset,GateName);
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Icon green=MakeIcon(false), red=MakeIcon(true);
    KeyboardLock keyboard;
    readonly HidGuard hid=new HidGuard();
    readonly System.Windows.Forms.Timer watch=new System.Windows.Forms.Timer{Interval=750};
    bool filtered;
    string HidHint(){
        var s=hid.Status;
        if(s=="")return "";
        if(s=="-")return L(" · 无匹配接口"," · No match");
        string label=(s.Contains("F")?L("飞行键已保护","Flight"):"")+(s.Contains("M")?(s.Contains("F")?"+":"")+L("媒体键","Media"):"");
        return " · "+label+(s.Contains("?")?" ?":"");
    }
    readonly Popup popup=new Popup();
    bool seenBridge;
    bool Locked {get{return keyboard!=null && keyboard.Active;}}
    static Color C(string value){return ColorTranslator.FromHtml("#"+value);}
    static System.Drawing.Drawing2D.GraphicsPath Round(float x,float y,float w,float h,float r){
        var path=new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(x,y,2*r,2*r,180,90);path.AddArc(x+w-2*r,y,2*r,2*r,270,90);
        path.AddArc(x+w-2*r,y+h-2*r,2*r,2*r,0,90);path.AddArc(x,y+h-2*r,2*r,2*r,90,90);
        path.CloseFigure();return path;
    }
    static void Box(Graphics g,Color c,float x,float y,float w,float h,float r){
        using(var b=new SolidBrush(c))using(var p=Round(x,y,w,h,r))g.FillPath(b,p);
    }
    static void Mark(Graphics g,bool locked,float x,float y,float side){
        var s=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(side/32f,side/32f);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Color top=C(locked?"FF9381":"7AF9D6"),bottom=C(locked?"FF475F":"19C8AF");
        using(var p=new Pen(top,4)){
            p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            int l=locked?9:13;
            g.DrawArc(p,l,3,14,14,180,180);g.DrawLine(p,l,10,l,16);
            if(locked)g.DrawLine(p,23,10,23,16);
        }
        using(var b=new System.Drawing.Drawing2D.LinearGradientBrush(new Point(4,12),new Point(25,31),top,bottom))
        using(var shape=Round(3,12,26,19,5))g.FillPath(b,shape);
        using(var b=new SolidBrush(C(locked?"601629":"093D41")))g.FillEllipse(b,12.5f,16,7,7);
        Box(g,C(locked?"601629":"093D41"),14,20,4,7,2);g.Restore(s);
    }
    static Icon MakeIcon(bool locked){
        using(var b=new Bitmap(32,32)){
            using(var g=Graphics.FromImage(b))Mark(g,locked,0,0,32);
            IntPtr h=b.GetHicon();
            try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}
        }
    }
    sealed class Popup:Form{
        bool locked,linked,filtered;int over;float scale;
        readonly LoginStartup startup=LoginStartup.Current();
        bool? autoStart;
        public Action Flip,Quit;
        void RefreshStartup(){
            try{autoStart=startup.ReadOrSet(null);}catch(Exception){autoStart=null;}
        }
        void ToggleStartup(){
            try{
                bool next=!startup.ReadOrSet(null);
                startup.ReadOrSet(next);
                RefreshStartup();
                if(autoStart!=next)throw new IOException();
                Invalidate();
            }catch(Exception){
                RefreshStartup();Invalidate();Hide();
                MessageBox.Show(L("无法更改开机自启。请检查 Windows 启动应用设置和启动文件夹中的 KeyRest 快捷方式。",
                                  "Couldn't change startup. Check Windows Startup apps and the KeyRest shortcut in your Startup folder."),
                                "KeyRest",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        public Popup(){
            FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;BackColor=C("151C27");
            using(var g=CreateGraphics())scale=g.DpiX/96f;
            ClientSize=new Size((int)(284*scale),(int)(260*scale));
            using(var path=Round(0,0,Width,Height,17*scale))Region=new Region(path);
            Deactivate+=delegate{Hide();};
        }
        public void SetFilter(bool next){
            if(filtered!=next){filtered=next;Invalidate();}
        }
        public void Open(bool active,bool ready,bool systemFilter){
            locked=active;linked=ready;filtered=systemFilter;over=0;RefreshStartup();Cursor=Cursors.Default;
            Point p=Cursor.Position;var a=Screen.FromPoint(p).WorkingArea;
            Location=new Point(Math.Max(a.Left+6,Math.Min(p.X-Width/2,a.Right-Width-8)),Math.Max(a.Top+6,Math.Min(a.Bottom-Height-8,p.Y-Height-10)));
#if !KEYREST_TEST
            Show();Activate();Invalidate();
#endif
        }
        int Hit(MouseEventArgs e){
            float x=e.X/scale,y=e.Y/scale;
            if(x<14||x>270)return 0;
            return y>=83&&y<=127?1:y>=170&&y<212?3:y>=214&&y<=254?2:0;
        }
        protected override void OnMouseMove(MouseEventArgs e){int h=Hit(e);if(h!=over){over=h;Cursor=h==0?Cursors.Default:Cursors.Hand;Invalidate();}}
        protected override void OnMouseLeave(EventArgs e){over=0;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            int h=Hit(e);if(h==3){ToggleStartup();return;}if(h>0){Hide();if(h==1)Flip();else Quit();}
        }
        static void LabelText(Graphics g,string t,int x,int y,int size,string color,bool bold){
            using(var f=new Font(L("Microsoft YaHei UI","Segoe UI"),size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(C(color)))g.DrawString(t,f,b,x<0?(284-g.MeasureString(t,f).Width)/2:x,y);
        }
        protected override void OnPaint(PaintEventArgs e){PaintCard(e.Graphics,scale,locked,linked,filtered,over,autoStart);}
        public static void PaintCard(Graphics g,float scale,bool locked,bool linked,bool filtered,int hover,bool? autoStart){
            g.ScaleTransform(scale,scale);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Box(g,C("394351"),0,0,284,260,17);Box(g,C("151C27"),1,1,282,258,16);
            Box(g,C(locked?"462932":"173C3E"),18,18,48,48,14);Mark(g,locked,27,26,30);
            LabelText(g,L("键盘休息","KeyRest"),77,16,18,"F6F8FC",true);
            LabelText(g,locked?L("已锁定  ·  鼠标可用","Locked  ·  Mouse active"):L("未锁定  ·  输入正常","Unlocked  ·  Ready"),78,44,13,"B6C1D1",false);
            string accent=locked?"FF897F":"64E7C6";
            Box(g,C(hover==1?(locked?"FFABA0":"92F5DD"):accent),15,83,254,44,11);
            LabelText(g,locked?L("解锁键盘","Unlock keyboard"):L("锁定键盘","Lock keyboard"),-1,94,16,"101B24",true);
            string info=linked?L("ASUS 热键已联动","ASUS hotkeys connected"):L("Windows 标准热键","Windows hotkeys");
            if(locked)info=(filtered?L("系统过滤","System filter"):L("基础拦截","Basic blocking"))+
                (linked?L("  ·  ASUS 已联动","  ·  ASUS connected"):"");
            Box(g,C(locked?(filtered?"64E7C6":"F6BF61"):(linked?"64E7C6":"80C7FF")),23,145,8,8,4);
            LabelText(g,info,38,139,13,"C7D3E2",false);
            using(var pen=new Pen(C("2C3544")))g.DrawLine(pen,19,168,265,168);
            if(hover==3)Box(g,C("293442"),15,172,254,38,8);
            using(var pen=new Pen(C("B9C6D5"),1.6f)){
                g.DrawRectangle(pen,20,184,16,11);g.DrawLine(pen,28,195,28,199);g.DrawLine(pen,23,199,33,199);
            }
            LabelText(g,L("开机自启","Start at sign-in"),42,180,14,"E4EBF5",false);
            if(autoStart.HasValue){
                Box(g,C(autoStart.Value?"64E7C6":"536173"),221,180,40,22,11);
                using(var knob=new SolidBrush(C(autoStart.Value?"103E38":"EDF2FA")))
                    g.FillEllipse(knob,autoStart.Value?242:224,183,16,16);
            }else LabelText(g,L("未知","Unknown"),207,181,12,"F6BF61",false);
            using(var pen=new Pen(C("2C3544")))g.DrawLine(pen,19,213,265,213);
            if(hover==2)Box(g,C("293442"),15,217,254,36,8);
            using(var pen=new Pen(C("B9C6D5"),1.6f)){g.DrawArc(pen,21,228,14,14,-55,290);g.DrawLine(pen,28,226,28,235);}
            LabelText(g,locked?L("解锁并退出","Unlock and quit"):L("退出键盘休息","Quit KeyRest"),42,224,14,"CDD6E2",false);
        }
    }

    static bool Linked(){
        try{using(var e=EventWaitHandle.OpenExisting(BridgeName,EventWaitHandleRights.Synchronize))return e.WaitOne(0);}
        catch(WaitHandleCannotBeOpenedException){return false;} catch(UnauthorizedAccessException){return false;}
    }
    void Toggle(){
        if(Locked){Unlock();return;}
        if(keyboard!=null)Unlock();
        keyboard=new KeyboardLock(gate);
        if(!keyboard.Start()){
            keyboard.Dispose();keyboard=null;
            tray.ShowBalloonTip(2500,L("键盘休息","KeyRest"),L("键盘锁定失败，请重试。","Could not lock the keyboard. Please try again."),ToolTipIcon.Error);return;
        }
        hid.Begin();filtered=hid.Filtered;Update();watch.Start();
#if !KEYREST_TEST
        if(!filtered)ExplainBasic();
        else if(hid.Status.Contains("?"))tray.ShowBalloonTip(3000,L("额外热键保护未确认","Extra hotkey protection incomplete"),L("部分按键仍可能生效。","Some shortcuts may still work."),ToolTipIcon.Warning);
#endif
        if(seenBridge&&!Linked())tray.ShowBalloonTip(2500,L("Windows 键盘已锁定","Windows keyboard locked"),L("ASUS 联动已断开，部分热键仍可能生效。","ASUS integration disconnected. Some hotkeys may still work."),ToolTipIcon.Warning);
    }
    void ExplainBasic(){
        tray.ShowBalloonTip(4000,L("仅启用基础拦截","Basic blocking only"),
            L("系统过滤未启用。已有的筛选键设置会保留，部分系统快捷键可能仍有效。",
              "System filter unavailable. Existing Filter Keys settings are preserved. Some system shortcuts may still work."),ToolTipIcon.Warning);
    }
    void CheckLock(){
        if(keyboard==null)return;
        if(!keyboard.Active || hid.WorkerLost){
            popup.Hide();
            if(Unlock())tray.ShowBalloonTip(4000,L("已解除键盘锁","Keyboard unlocked"),
                L("保护进程已退出。请重新锁定。","A protection component stopped. Lock again to retry."),ToolTipIcon.Warning);
            return;
        }
        bool active=hid.Filtered;
        if(filtered!=active){
            filtered=active;popup.SetFilter(active);Update();
            if(!active)ExplainBasic();
        }
    }
    bool Unlock(){
        watch.Stop();filtered=false;
        bool restored=hid.End();
        if(keyboard!=null){keyboard.Dispose();keyboard=null;}
        gate.Reset();
        if(!hid.Restored())restored=false;
        if(!restored)tray.ShowBalloonTip(5000,L("请检查键盘","Check your keyboard"),
            L("无法确认恢复。若输入变慢，请在 Windows 辅助功能的键盘设置中检查筛选键。必要时重启。",
              "Restore unconfirmed. For slow typing, check Filter Keys under Windows Accessibility > Keyboard. Restart if needed."),ToolTipIcon.Warning);
        Update();
        return restored;
    }
    void Update(){
        if(tray.Icon!=(Locked?red:green))tray.Icon=Locked?red:green;
        bool linked=Linked();seenBridge|=linked;
        string hint=Locked
            ? L("键盘休息 · 已锁定 · ","KeyRest · Locked · ")+(filtered?L("系统过滤","System filter"):L("基础拦截","Basic"))+
              (linked?" · ASUS":"")+HidHint()
            : L("键盘休息 · 未锁定 · ","KeyRest · Unlocked · ")+(linked?L("ASUS 已联动","ASUS connected"):L("Windows 标准热键","Windows hotkeys"));
        if(hint.Length>63)hint=hint.Substring(0,63);
        if(tray.Text!=hint)tray.Text=hint;
    }
    KeyRest(){
        gate.Reset();
        popup.Flip=Toggle;popup.Quit=ExitThread;
        watch.Tick+=delegate{CheckLock();};
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Left){popup.Hide();Toggle();}
            if(e.Button==MouseButtons.Right)popup.Open(Locked,Linked(),filtered);
        };
        tray.MouseMove+=delegate{Update();};
        Update();
#if !KEYREST_TEST
        var window=popup.Handle;
        Microsoft.Win32.SystemEvents.SessionSwitch+=SessionChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
        tray.Visible=true;
#endif
    }
    // Do not leave system-wide extra HID collections disabled across user switches.
    void ReleaseForSession(){
        if(popup.IsDisposed||!popup.IsHandleCreated)return;
        if(popup.InvokeRequired){popup.BeginInvoke(new Action(ReleaseForSession));return;}
        if(keyboard!=null){popup.Hide();Unlock();}
    }
    void SessionChanged(object sender,Microsoft.Win32.SessionSwitchEventArgs args){
        if(args.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock ||
           args.Reason==Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect ||
           args.Reason==Microsoft.Win32.SessionSwitchReason.RemoteDisconnect)ReleaseForSession();
    }
    void PowerChanged(object sender,Microsoft.Win32.PowerModeChangedEventArgs args){
        if(args.Mode==Microsoft.Win32.PowerModes.Suspend)ReleaseForSession();
    }
    protected override void ExitThreadCore(){
#if !KEYREST_TEST
        Microsoft.Win32.SystemEvents.SessionSwitch-=SessionChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged-=PowerChanged;
#endif
        Unlock();watch.Dispose();tray.Visible=false;tray.Dispose();popup.Dispose();gate.Dispose();base.ExitThreadCore();
    }
    [STAThread] static void Main(string[] args){
        if(args.Length==1 && args[0]=="--guard-worker"){Environment.ExitCode=HidGuard.Worker();return;}
        SetProcessDPIAware();Application.EnableVisualStyles();
        if(args.Length>0&&args[0]=="preview"){
            Chinese=args.Length>1 && args[1]=="zh";
            using(var b=new Bitmap(760,413)){
                using(var g=Graphics.FromImage(b)){
                    g.Clear(C("0C111B"));
                    for(int n=0;n<2;n++){
                        var s=g.Save();g.TranslateTransform(16+n*374,16);
                        Popup.PaintCard(g,1.25f,n==1,n==1,n==1,0,n==1);g.Restore(s);
                        using(var i=MakeIcon(n==1))g.DrawIcon(i,new Rectangle(180+n*374,366,20,20));
                    }
                }b.Save("preview.png",System.Drawing.Imaging.ImageFormat.Png);
            }return;
        }
        bool first;
        using(var instance=new Mutex(true,@"Local\KeyRest.App.1",out first)){
            if(!first){
                MessageBox.Show(L("键盘休息已在运行。切换运行权限前请先从托盘退出。","KeyRest is already running. Quit it from the tray before changing permissions."),"KeyRest");
                return;
            }
            var app=new KeyRest();
            Application.ThreadException+=delegate{app.ExitThread();};
            Application.Run(app);
        }
    }
}
