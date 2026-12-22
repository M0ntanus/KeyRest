using System;
using System.IO;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// One process per lock. Its stdin is private to the tray process. On normal
// unlock or unexpected parent exit the pipe closes and the worker restores
// only the collections that it successfully changed.
internal sealed class HidGuard {
    Process child;
    string status="";
    bool hasBridge;
    internal static bool? ExternalFlight(bool locked,int timeout){
#if KEYREST_TEST
        return null;
#else
        string name=locked?@"Local\KeyRest.Flight.Blocked.1":@"Local\KeyRest.Flight.Restored.1";
        try{
            using(var e=EventWaitHandle.OpenExisting(name,System.Security.AccessControl.EventWaitHandleRights.Synchronize))
                return e.WaitOne(timeout);
        }catch(WaitHandleCannotBeOpenedException){return null;}
         catch(UnauthorizedAccessException){return null;}
#endif
    }
    internal bool Restored(){
        bool ok=!hasBridge || ExternalFlight(false,1500)==true;
        hasBridge=false;
        return ok;
    }
    internal static bool Elevated(){
        using(var user=WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
    }
    internal static int Worker(){
        if(!Elevated() || !Console.IsInputRedirected || !Console.IsOutputRedirected ||
           Console.ReadLine()!="KeyRest/1")return 2;
        var lease=new Lease(new WindowsHid());
        bool released=false;
        try{
            Console.WriteLine(lease.Acquire(ExternalFlight(true,0).HasValue));
            Console.Out.Flush();
            Console.ReadLine();
        }catch(Exception){/* broken pipe or device removal */}
        finally{released=lease.Release();}
        return released?0:3;
    }
    internal string Status{
        get{
            var s=child!=null && child.HasExited?"?":status;
            if(!hasBridge)return s;
            return (ExternalFlight(true,0)==true?"F":"?")+(s=="-"?"":s);
        }
    }
    internal void Begin(){
        status="";
#if !KEYREST_TEST
        hasBridge=ExternalFlight(true,1500).HasValue;
        if(!Elevated())return;
        try{
            child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--hid-worker"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            });
            child.StandardInput.WriteLine("KeyRest/1");
            child.StandardInput.Flush();
            var output=child.StandardOutput.ReadLineAsync();
            if(!output.Wait(3500)||output.Result==null)throw new IOException();
            string[] counts=output.Result.Split(',');
            if(counts.Length!=3)throw new IOException();
            status=(counts[0]!="0"?"F":"")+(counts[1]!="0"?"M":"")+(counts[2]!="0"?"?":"");
            if(status=="")status="-";
        }catch(Exception){
            End();status="?";
        }
#endif
    }
    internal bool End(){
        status="";
        if(child==null)return true;
        try{
            child.StandardInput.Close();
            return child.WaitForExit(3000)&&child.ExitCode==0;
        }catch(Exception){return false;}
        finally{child.Dispose();child=null;}
    }
}
