using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

// FILTERKEYS is scoped to the interactive Windows desktop. It is a filter for
// all keys, not a list of Game Bar accelerators. No per-key input is needed.
[StructLayout(LayoutKind.Sequential)]
internal struct FilterOptions {
    internal uint Size, Flags, Wait, Delay, Repeat, Bounce;
    internal const uint On=1, Available=2, Bytes=24;
    internal static FilterOptions ForLock {
        get {
            // Longest documented SlowKeys interval. No repeat, shortcut, prompt
            // or beep. The low-level hook continues to block delivered keys.
            return new FilterOptions{Size=Bytes,Flags=On|Available,Wait=20000};
        }
    }
    internal bool Same(FilterOptions x) {
        return Size==x.Size && Flags==x.Flags && Wait==x.Wait &&
            Delay==x.Delay && Repeat==x.Repeat && Bounce==x.Bounce;
    }
    internal string Signature {
        get {return String.Format(CultureInfo.InvariantCulture,"{0}/{1}/{2}/{3}/{4}/{5}",Size,Flags,Wait,Delay,Repeat,Bounce);}
    }
}
internal interface IFilterSettings {
    bool Read(out FilterOptions state);
    bool Set(FilterOptions state);
}
internal sealed class DesktopFilter : IFilterSettings {
    const uint SPI_GETFILTERKEYS=0x32,SPI_SETFILTERKEYS=0x33;
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]
    static extern bool SystemParametersInfo(uint action,uint size,ref FilterOptions options,uint flags);
    public bool Read(out FilterOptions state) {
        state=new FilterOptions{Size=FilterOptions.Bytes};
        return SystemParametersInfo(SPI_GETFILTERKEYS,state.Size,ref state,0);
    }
    public bool Set(FilterOptions state) {
        // No SPIF_UPDATEINIFILE. Never write the user's saved accessibility preferences.
        return SystemParametersInfo(SPI_SETFILTERKEYS,state.Size,ref state,0);
    }
}

// Both ends of the private pipe take their own snapshot before the first
// change. Neither applies a configuration supplied by the other process.
internal sealed class InputFilter {
    readonly IFilterSettings api;
    readonly FilterOptions original;
    internal readonly bool Eligible;
    bool responsible;
    internal InputFilter(IFilterSettings settings) {
        api=settings;
        Eligible=api.Read(out original) && original.Size==FilterOptions.Bytes &&
            (original.Flags&(FilterOptions.On|FilterOptions.Available))==FilterOptions.Available;
    }
    internal string Signature {get{return Eligible?original.Signature:"skip";}}
    internal bool PrepareBackup(string peer) {
        if(peer!=Signature)return false;
        responsible=Eligible;
        return true;
    }
    internal bool Apply() {
        FilterOptions now;
        if(!Eligible || !api.Read(out now) || !now.Same(original))return false;
        responsible=true;
        if(api.Set(FilterOptions.ForLock) && Active)return true;
        Restore();
        return false;
    }
    internal bool Active {
        get {FilterOptions now;return responsible && api.Read(out now) && now.Same(FilterOptions.ForLock);}
    }
    internal bool Restore() {
        if(!responsible)return true;
        for(int n=0;n<6;n++){
            FilterOptions now;
            if(api.Read(out now)){
                // Respect changes made in Windows Settings while locked. Also
                // covers the other process having already restored the original.
                if(!now.Same(FilterOptions.ForLock)){
                    responsible=false;
                    return true;
                }
                if(api.Set(original) && api.Read(out now) && now.Same(original)){
                    responsible=false;
                    return true;
                }
            }
            Thread.Sleep(40);
        }
        return false;
    }
}
