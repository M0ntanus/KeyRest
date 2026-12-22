using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Manage plain shortcuts to this executable in this user's Startup folder.
// Never edit system policy, scheduled tasks or shortcuts with custom arguments.
internal sealed class LoginStartup {
    readonly string folder,exe;
    internal LoginStartup(string directory,string target){
        folder=directory;
        exe=Path.GetFullPath(target);
    }
    internal static LoginStartup Current(){
#if KEYREST_TEST
        return new LoginStartup(Path.Combine(Path.GetTempPath(),"KeyRest-"+Guid.NewGuid().ToString("N")),
                                System.Windows.Forms.Application.ExecutablePath);
#else
        return new LoginStartup(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                                System.Windows.Forms.Application.ExecutablePath);
#endif
    }
    internal bool Blocked(string file){
#if !KEYREST_TEST
        using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder")){
            var state=key==null?null:key.GetValue(Path.GetFileName(file)) as byte[];
            if(state!=null && state.Length>0 && (state[0]==3 || state[0]==7))return true;
        }
#endif
        return false;
    }
    static bool Owned(dynamic shell,string path,string target){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
        dynamic link=shell.CreateShortcut(path);
        try{
            string actual=link.TargetPath;
            return !String.IsNullOrEmpty(actual) && String.IsNullOrWhiteSpace((string)link.Arguments) &&
                String.Equals(actual,target,StringComparison.OrdinalIgnoreCase);
        }finally{Marshal.FinalReleaseComObject(link);}
    }
    internal bool ReadOrSet(bool? wanted){
        if(String.IsNullOrEmpty(folder))throw new DirectoryNotFoundException();
        if(!Directory.Exists(folder)){
            if(wanted!=true)return false;
            Directory.CreateDirectory(folder);
        }
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
        try{
            var matches=new List<string>();
            foreach(string path in Directory.GetFiles(folder,"*.lnk")){
                if(!Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase))continue;
                try{if(Owned(shell,path,exe))matches.Add(path);}
                catch(COMException){continue;} // Unrelated malformed shortcut
            }
            if(!wanted.HasValue)return matches.Exists(path=>!Blocked(path));
            if(!wanted.Value){
                foreach(string path in matches)
                    if(Owned(shell,path,exe))File.Delete(path);
                return false;
            }
            if(matches.Count>0){
                if(!matches.Exists(path=>!Blocked(path)))throw new UnauthorizedAccessException();
                return true;
            }
            string dest=Path.Combine(folder,"KeyRest.lnk");
            if(File.Exists(dest)||Directory.Exists(dest))throw new IOException("KeyRest.lnk");
            if(Blocked(dest))throw new UnauthorizedAccessException();
            dynamic shortcut=shell.CreateShortcut(dest);
            try{
                shortcut.TargetPath=exe;
                shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
                shortcut.IconLocation=exe+",0";
                shortcut.Description="KeyRest";
                shortcut.Save();
            }finally{Marshal.FinalReleaseComObject(shortcut);}
            return Owned(shell,dest,exe);
        }finally{Marshal.FinalReleaseComObject(shell);}
    }
}
