using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

// Only a single, unambiguous collection on a keyboard's own interface qualifies.
// Never infer the purpose of a collection from a VID, model, language or slot number.
internal enum Purpose { Other, Keyboard, Media, Flight, Power, Vendor }
internal sealed class Collection {
    internal string Id, Parent;
    internal Purpose Kind;
    internal int State;
    internal static Purpose Classify(string[] hardware){
        var usages=hardware.Where(x=>x.StartsWith("HID_DEVICE_UP:",StringComparison.OrdinalIgnoreCase))
            .Select(x=>x.ToUpperInvariant()).Distinct().ToArray();
        if(usages.Length!=1)return Purpose.Other;
        switch(usages[0]){
            case "HID_DEVICE_UP:0001_U:0006":return Purpose.Keyboard;
            case "HID_DEVICE_UP:0001_U:000C":return Purpose.Flight;
            case "HID_DEVICE_UP:000C_U:0001":return Purpose.Media;
            case "HID_DEVICE_UP:0001_U:0080":return Purpose.Power;
            default:return usages[0].StartsWith("HID_DEVICE_UP:FF")?Purpose.Vendor:Purpose.Other;
        }
    }
    internal static IEnumerable<Collection> Targets(IEnumerable<Collection> nodes){
        foreach(var family in nodes.Where(c=>!String.IsNullOrEmpty(c.Parent)).GroupBy(c=>c.Parent)){
            if(family.Count(c=>c.Kind==Purpose.Keyboard)!=1 ||
               !family.Any(c=>c.Kind==Purpose.Keyboard && c.State==0))continue;
            foreach(var kind in new[]{Purpose.Flight,Purpose.Media}){
                var match=family.Where(c=>c.Kind==kind).ToArray();
                if(match.Length==1 && match[0].State==0)yield return match[0];
            }
        }
    }
}
internal interface IDevices {
    List<Collection> Read();
    int Status(Collection item);
    bool Change(Collection item,bool disable);
}

internal sealed class WindowsHid : IDevices {
    const uint PresentHid=0x100|1; // CM_GETIDLIST_FILTER_PRESENT | FILTER_ENUMERATOR
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern uint CM_Get_Device_ID_List_SizeW(out uint size,string filter,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] buffer,uint count,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern uint CM_Get_DevNode_Registry_PropertyW(uint node,uint prop,out uint type,[Out] byte[] data,ref uint size,uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Disable_DevNode(uint node,uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Enable_DevNode(uint node,uint flags);
    static Collection Inspect(string id,out uint node){
        uint parent,flags,problem,type,len=4096;
        node=0;
        if(!id.StartsWith(@"HID\",StringComparison.OrdinalIgnoreCase) ||
           CM_Locate_DevNodeW(out node,id,0)!=0 || CM_Get_Parent(out parent,node,0)!=0 ||
           CM_Get_DevNode_Status(out flags,out problem,node,0)!=0)return null;
        var data=new byte[len];
        if(CM_Get_DevNode_Registry_PropertyW(node,2,out type,data,ref len,0)!=0 || type!=7)return null;
        var ids=System.Text.Encoding.Unicode.GetString(data,0,(int)len).Split('\0');
        return new Collection{Id=id, Parent=parent.ToString(),Kind=Collection.Classify(ids),
            State=problem!=0?(int)problem:((flags&8)!=0?0:-2)};
    }
    public List<Collection> Read(){
        for(int attempt=0;attempt<3;attempt++){
            uint n;
            if(CM_Get_Device_ID_List_SizeW(out n,"HID",PresentHid)!=0 || n>4194304)break;
            var chars=new char[n];
            if(CM_Get_Device_ID_ListW("HID",chars,n,PresentHid)!=0)continue;
            var list=new List<Collection>();
            foreach(string id in new string(chars).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries)){
                uint node;var item=Inspect(id,out node);if(item!=null)list.Add(item);
            }
            return list;
        }
        throw new InvalidOperationException("HID enumeration unavailable");
    }
    public int Status(Collection item){
        uint node;var now=Inspect(item.Id,out node);
        return now==null || now.Kind!=item.Kind ? -1 : now.State;
    }
    public bool Change(Collection item,bool disable){
        if(item.Kind!=Purpose.Flight && item.Kind!=Purpose.Media)return false;
        uint node;var now=Inspect(item.Id,out node);
        if(now==null || now.Kind!=item.Kind || now.State!=(disable?0:22))return false;
        if(disable && now.Parent!=item.Parent)return false;
        // No CM_DISABLE_PERSIST. Never disable a parent or a whole keyboard.
        return disable?CM_Disable_DevNode(node,0)==0:CM_Enable_DevNode(node,0)==0;
    }
}

internal sealed class Lease {
    readonly IDevices devices;
    readonly List<Collection> owned=new List<Collection>();
    internal Lease(IDevices api){devices=api;}
    internal string Acquire(bool flightManaged=false){
        int flight=0,media=0,failed=0;
        foreach(var item in Collection.Targets(devices.Read())){
            if(flightManaged && item.Kind==Purpose.Flight)continue;
            if(!devices.Change(item,true)){failed++;continue;}
            owned.Add(item);
            if(devices.Status(item)!=22){failed++;continue;}
            if(item.Kind==Purpose.Flight)flight++;else media++;
        }
        return String.Format("{0},{1},{2}",flight,media,failed);
    }
    internal bool Release(){
        for(int retry=0;retry<8 && owned.Count>0;retry++){
            for(int i=owned.Count-1;i>=0;i--){
                var item=owned[i];
                try{
                    if(devices.Status(item)==22)devices.Change(item,false);
                    if(devices.Status(item)==0)owned.RemoveAt(i);
                }catch(Exception){/* retry other collections independently */}
            }
            if(owned.Count>0)Thread.Sleep(125);
        }
        return owned.Count==0;
    }
}
