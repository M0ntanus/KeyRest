#if KEYREST_TEST
using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
class Checks {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static int count;
    static void Check(bool ok,string msg){count++;if(!ok)throw new Exception(msg);}
    [STAThread] static void Main(string[] args){ KeyRest.Chinese=args.Length>0 && args[0]=="zh";
        var policy=new KeyPolicy();
        foreach(int vk in new[]{8,13,16,18,27,32,65,91,92,112,123,124,135,144,160,163,165,166,172,173,174,175,176,177,178,179,180,181,182,183,226,231,254}){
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
        using(var marker=new EventWaitHandle(true,EventResetMode.ManualReset,@"Local\KeyRest.UI.Test.GHelper.1")){
            for(int i=0;i<5;i++){
                bool locked=false;
                foreach(var b in new[]{MouseButtons.Right,MouseButtons.Left,MouseButtons.Right,MouseButtons.Left}){
                    click.Invoke(tray,new object[]{new MouseEventArgs(b,1,0,0,0)});
                    if(b==MouseButtons.Left)locked=!locked;
                    Check(signal.WaitOne(0)==locked,"bridge signal");
                    Check(tray.Text.Contains(locked?KeyRest.L("已锁定","Locked"):KeyRest.L("未锁定","Unlocked")),"tray");
                    if(b==MouseButtons.Left)Check(tray.Text.Contains("ASUS"),"hotplug");
                }
            }
            click.Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
            using(var handle=EventWaitHandle.OpenExisting(@"Local\KeyRest.UI.Test.Lock.1")){
                app.ExitThread();Check(!handle.WaitOne(0),"exit releases gate");
            }
        }
        Console.WriteLine("PASS "+count+" checks, native hook lifecycle (test callback passes through)");
    }
}
#endif

