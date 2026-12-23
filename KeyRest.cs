using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

[assembly:System.Reflection.AssemblyProduct("KeyRest")]
[assembly:System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("2.0.0.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("2.0.0-lab")]

class KeyRest : ApplicationContext {
    internal static bool Chinese = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
    internal static string L(string zh,string en){return Chinese?zh:en;}
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Icon green=MakeIcon(false), red=MakeIcon(true);
    readonly DriverLock keyboard;
    readonly System.Windows.Forms.Timer watch=new System.Windows.Forms.Timer{Interval=Protocol.PollMs};
    readonly Popup popup=new Popup();
    bool Locked {get{return keyboard.Active;}}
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
        bool locked;int over;float scale;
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
            ClientSize=new Size((int)(284*scale),(int)(224*scale));
            using(var path=Round(0,0,Width,Height,17*scale))Region=new Region(path);
            Deactivate+=delegate{Hide();};
        }
        public void Open(bool active){
            locked=active;over=0;RefreshStartup();Cursor=Cursors.Default;
            Point p=Cursor.Position;var a=Screen.FromPoint(p).WorkingArea;
            Location=new Point(Math.Max(a.Left+6,Math.Min(p.X-Width/2,a.Right-Width-8)),Math.Max(a.Top+6,Math.Min(a.Bottom-Height-8,p.Y-Height-10)));
#if !KEYREST_TEST
            Show();Activate();Invalidate();
#endif
        }
        int Hit(MouseEventArgs e){
            float x=e.X/scale,y=e.Y/scale;
            if(x<14||x>270)return 0;
            return y>=83&&y<=127?1:y>=134&&y<176?3:y>=178&&y<=218?2:0;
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
        protected override void OnPaint(PaintEventArgs e){PaintCard(e.Graphics,scale,locked,over,autoStart);}
        public static void PaintCard(Graphics g,float scale,bool locked,int hover,bool? autoStart){
            g.ScaleTransform(scale,scale);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Box(g,C("394351"),0,0,284,224,17);Box(g,C("151C27"),1,1,282,222,16);
            Box(g,C(locked?"462932":"173C3E"),18,18,48,48,14);Mark(g,locked,27,26,30);
            LabelText(g,L("键盘休息","KeyRest"),77,16,18,"F6F8FC",true);
            LabelText(g,locked?L("已锁定  ·  鼠标可用","Locked  ·  Mouse active"):L("未锁定  ·  输入正常","Unlocked  ·  Ready"),78,44,13,"B6C1D1",false);
            string accent=locked?"FF897F":"64E7C6";
            Box(g,C(hover==1?(locked?"FFABA0":"92F5DD"):accent),15,83,254,44,11);
            LabelText(g,locked?L("解锁键盘","Unlock keyboard"):L("锁定键盘","Lock keyboard"),-1,94,16,"101B24",true);
            if(hover==3)Box(g,C("293442"),15,136,254,38,8);
            using(var pen=new Pen(C("B9C6D5"),1.6f)){
                g.DrawRectangle(pen,20,148,16,11);g.DrawLine(pen,28,159,28,163);g.DrawLine(pen,23,163,33,163);
            }
            LabelText(g,L("开机自启","Start at sign-in"),42,144,14,"E4EBF5",false);
            if(autoStart.HasValue){
                Box(g,C(autoStart.Value?"64E7C6":"536173"),221,144,40,22,11);
                using(var knob=new SolidBrush(C(autoStart.Value?"103E38":"EDF2FA")))
                    g.FillEllipse(knob,autoStart.Value?242:224,147,16,16);
            }else LabelText(g,L("未知","Unknown"),207,145,12,"F6BF61",false);
            using(var pen=new Pen(C("2C3544")))g.DrawLine(pen,19,177,265,177);
            if(hover==2)Box(g,C("293442"),15,181,254,36,8);
            using(var pen=new Pen(C("B9C6D5"),1.6f)){g.DrawArc(pen,21,192,14,14,-55,290);g.DrawLine(pen,28,190,28,199);}
            LabelText(g,locked?L("解锁并退出","Unlock and quit"):L("退出键盘休息","Quit KeyRest"),42,188,14,"CDD6E2",false);
        }
    }

    static string Explain(Problem problem){
        switch(problem){
            case Problem.Missing:return L("没有找到 KeyRest 键盘驱动。","KeyRest keyboard driver not found.");
            case Problem.Permission:return L("当前账户无权使用开发版驱动。","Access to the development driver was denied.");
            case Problem.Mismatch:return L("程序与驱动版本不兼容。","The driver and app versions do not match.");
            case Problem.Held:return L("请先松开按键，再单击锁定。","Release the keys, then click to lock.");
            case Problem.Desktop:return L("请检查鼠标并返回本地桌面。","Check the mouse and return to the local desktop.");
            case Problem.Disconnected:return L("与驱动的连接已断开，输入保护已停止。","The driver connection was lost. Protection stopped.");
            default:return L("键盘驱动尚未就绪。","The keyboard driver is not ready.");
        }
    }
    void RefreshTray(Problem error){
        tray.Icon=Locked?red:green;
        tray.Text=Locked?L("键盘休息 · 已锁定 · 鼠标可用","KeyRest · Locked · Mouse active"):
            L("键盘休息 · 未锁定","KeyRest · Unlocked");
        if(error!=Problem.None){
            popup.Hide();
#if !KEYREST_TEST
            tray.ShowBalloonTip(4000,tray.Text,Explain(error),ToolTipIcon.Warning);
#endif
        }
    }
    void Toggle(){
        if(Locked){Unlock();return;}
        Problem error=keyboard.Start();
        watch.Enabled=Locked;
        RefreshTray(error);
    }
    void CheckLock(){
        Problem error=keyboard.Refresh();
        if(!Locked){watch.Stop();RefreshTray(error);}
    }
    void Unlock(){
        watch.Stop();
        keyboard.Dispose();
        RefreshTray(Problem.None);
    }
    internal KeyRest(DriverLock driver){
        keyboard=driver;
        popup.Flip=Toggle;popup.Quit=ExitThread;
        watch.Tick+=delegate{CheckLock();};
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Left){popup.Hide();Toggle();}
            if(e.Button==MouseButtons.Right)popup.Open(Locked);
        };
        RefreshTray(Problem.None);
#if !KEYREST_TEST
        var window=popup.Handle;
        Microsoft.Win32.SystemEvents.SessionSwitch+=SessionChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
        tray.Visible=true;
#endif
    }
    void ReleaseForSession(){
        if(popup.IsDisposed||!popup.IsHandleCreated)return;
        if(popup.InvokeRequired){
            try{popup.BeginInvoke(new Action(ReleaseForSession));}catch(InvalidOperationException){}
            return;
        }
        if(Locked){popup.Hide();Unlock();}
    }
    void SessionChanged(object sender,Microsoft.Win32.SessionSwitchEventArgs args){ReleaseForSession();}
    void PowerChanged(object sender,Microsoft.Win32.PowerModeChangedEventArgs args){
        if(args.Mode!=Microsoft.Win32.PowerModes.StatusChange)ReleaseForSession();
    }
    protected override void ExitThreadCore(){
#if !KEYREST_TEST
        Microsoft.Win32.SystemEvents.SessionSwitch-=SessionChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged-=PowerChanged;
#endif
        Unlock();watch.Dispose();tray.Visible=false;tray.Dispose();popup.Dispose();
        green.Dispose();red.Dispose();base.ExitThreadCore();
    }
    [STAThread] static void Main(string[] args){
        SetProcessDPIAware();Application.EnableVisualStyles();
        if(args.Length>0&&args[0]=="preview"){
            Chinese=args.Length>1 && args[1]=="zh";
            using(var b=new Bitmap(760,368)){
                using(var g=Graphics.FromImage(b)){
                    g.Clear(C("0C111B"));
                    for(int n=0;n<2;n++){
                        var s=g.Save();g.TranslateTransform(16+n*374,16);
                        Popup.PaintCard(g,1.25f,n==1,0,n==1);g.Restore(s);
                        using(var i=MakeIcon(n==1))g.DrawIcon(i,new Rectangle(180+n*374,321,20,20));
                    }
                }b.Save("preview.png",System.Drawing.Imaging.ImageFormat.Png);
            }return;
        }
        bool first;
        using(var instance=new Mutex(true,@"Local\KeyRest.App.1",out first)){
            if(!first){
                MessageBox.Show(L("键盘休息已在运行。","KeyRest is already running."),"KeyRest");
                return;
            }
            var app=new KeyRest(new DriverLock(()=>new KeyboardPort(),LocalSession.Available,LocalSession.HandsOff));
            Application.ThreadException+=delegate{app.ExitThread();};
            Application.Run(app);
        }
    }
}
