using System;
using System.IO;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading;

// One short-lived recovery process per lock. Losing the parent closes its
// stdin. The tray also has a rollback snapshot if the worker exits first.
internal sealed class HidGuard {
    Process child;
    string status="";
    bool hasBridge,deviceMode;
    InputFilter filter=null;
    internal bool Filtered {get{return filter!=null && filter.Active;}}
    internal bool WorkerLost {get{return child!=null && child.HasExited;}}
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
    const string Protocol="KeyRest/3 ";
    // A closed pipe detects an exit. A missing heartbeat detects a stalled UI.
    internal static string ReadSignal(Func<string> read,int timeout){
        var pending=System.Threading.Tasks.Task.Run(read);
        return pending.Wait(timeout)?pending.Result:null;
    }
    internal bool Renew(){
        if(child==null)return true;
        try{
            if(child.HasExited)return false;
            child.StandardInput.WriteLine(".");
            child.StandardInput.Flush();
            return true;
        }catch(IOException){return false;}catch(InvalidOperationException){return false;}
    }
    internal static int Worker(){
        if(!Console.IsInputRedirected || !Console.IsOutputRedirected)return 2;
        string hello=ReadSignal(Console.ReadLine,LockHealth.StartupMs);
        if(hello==null || !hello.StartsWith(Protocol,StringComparison.Ordinal))return 2;
        bool first;
        using(var unique=new Mutex(true,@"Local\KeyRest.Recovery.2",out first)){
            if(!first)return 2;
            var backup=new InputFilter(new DesktopFilter());
            if(!backup.PrepareBackup(hello.Substring(Protocol.Length)))return 2;
            var lease=new Lease(new WindowsHid());
            bool released=false,restored=false;
            try{
                Console.WriteLine("Ready");
                Console.Out.Flush();
                string command=ReadSignal(Console.ReadLine,LockHealth.TimeoutMs);
                if(command=="hold" || (command=="hid" && Elevated())){
                    // Only the explicitly elevated mode may pause HID collections.
                    Console.WriteLine(command=="hid"?lease.Acquire(ExternalFlight(true,0).HasValue):"0,0,0");
                    Console.Out.Flush();
                    while(ReadSignal(Console.ReadLine,LockHealth.TimeoutMs)=="."){}
                }
            }catch(Exception){/* broken pipe, device removal or abnormal exit */}
            finally{
                restored=backup.Restore();
                released=lease.Release();
            }
            return released && restored?0:3;
        }
    }
    string Reply(int timeout){
        var output=child.StandardOutput.ReadLineAsync();
        if(!output.Wait(timeout) || output.Result==null)throw new IOException();
        return output.Result;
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
        hasBridge=ExternalFlight(true,0).HasValue;
        bool elevated=Elevated();
        try{
            filter=new InputFilter(new DesktopFilter());
            if(filter.Eligible || elevated){
                child=Process.Start(new ProcessStartInfo(typeof(HidGuard).Assembly.Location,"--guard-worker"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
                });
                child.StandardInput.WriteLine(Protocol+filter.Signature);
                child.StandardInput.Flush();
                if(Reply(3000)!="Ready" || child.HasExited)throw new IOException();
                // Do not change Filter Keys until the independent restorer is ready.
                filter.Apply();
                deviceMode=elevated;
                child.StandardInput.WriteLine(deviceMode?"hid":"hold");
                child.StandardInput.Flush();
                string[] counts=Reply(3500).Split(',');
                if(counts.Length!=3 || child.HasExited)throw new IOException();
                if(elevated){
                    status=(counts[0]!="0"?"F":"")+(counts[1]!="0"?"M":"")+(counts[2]!="0"?"?":"");
                    if(status=="")status="-";
                }
            }
        }catch(Exception){
            End();status="?";
        }
        if(hasBridge)ExternalFlight(true,1500);
#endif
    }
    internal bool End(){
        status="";
        // Drop the filter before waiting on device restoration so the tray can
        // release it even if the worker was terminated or a driver is slow.
        bool ok=filter==null || filter.Restore();
        bool devicesOk=true;
        if(child!=null){
            try{
                child.StandardInput.Close();
                bool exited=child.WaitForExit(3000);
                devicesOk=!deviceMode || (exited && child.ExitCode==0);
            }catch(Exception){devicesOk=!deviceMode;}
            finally{child.Dispose();child=null;}
        }
        // In ordinary mode a verified local restore is sufficient even if
        // the worker is gone. Only the elevated worker owns a device lease.
        if(!ok)ok=filter.Restore();
        filter=null;deviceMode=false;
        return ok && devicesOk;
    }
}
