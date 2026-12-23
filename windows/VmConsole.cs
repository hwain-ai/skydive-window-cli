using System;
using System.Management;
using System.Text;

// The caller invokes Verify immediately before each command. Only Hyper-V devices
// associated with the named local VM receive input. There is no host input fallback.
internal sealed class VmConsole : IDisposable {
    const int Width=1024, Height=768;
    readonly ManagementScope scope = new ManagementScope(@"\\.\root\virtualization\v2");
    readonly string name;
    ManagementObject computer, keyboard, mouse;
    bool disposed;
    internal string Id {get; private set;}

    internal VmConsole(string name) {
        if (String.IsNullOrWhiteSpace(name)) throw new ArgumentException("A local VM name is required.", "name");
        this.name=name;
        scope.Connect();
        Verify();
    }

    // Compare names as data rather than adding user text to a WQL query.
    static ManagementObject One(ManagementObjectCollection rows,string kind,Func<ManagementObject,bool> include) {
        ManagementObject found=null;
        try {
            using(rows) foreach(ManagementObject item in rows) {
                bool keep=false;
                try {
                    if(!include(item)) continue;
                    if(found!=null) throw new InvalidOperationException("Ambiguous Hyper-V "+kind+".");
                    found=item;
                    keep=true;
                } finally {if(!keep)item.Dispose();}
            }
            if(found==null) throw new InvalidOperationException("No matching Hyper-V "+kind+".");
            return found;
        } catch { if(found!=null)found.Dispose(); throw; }
    }
    ManagementObject Find(string query,string kind,Func<ManagementObject,bool> include) {
        using(var search=new ManagementObjectSearcher(scope,new ObjectQuery(query)))
            return One(search.Get(),kind,include);
    }
    static ManagementObject Device(ManagementObject vm,string type) {
        return One(vm.GetRelated(type,"Msvm_SystemDevice",null,null,"PartComponent","GroupComponent",false,null),
            type,d=>String.Equals((string)d["SystemName"],(string)vm["Name"],StringComparison.OrdinalIgnoreCase));
    }
    static bool Same(ManagementObject previous,ManagementObject current) {
        return String.Equals(previous.Path.RelativePath,current.Path.RelativePath,StringComparison.OrdinalIgnoreCase);
    }
    internal void Verify() {
        if(disposed)throw new ObjectDisposedException("VmConsole");
        ManagementObject vm=null,keys=null,pointer=null;
        try {
            vm=Find("SELECT * FROM Msvm_ComputerSystem","virtual machine",
                m=>String.Equals((string)m["ElementName"],name,StringComparison.OrdinalIgnoreCase));
            Guid guid;
            if(!Guid.TryParse((string)vm["Name"],out guid) || guid==Guid.Empty || Convert.ToUInt16(vm["EnabledState"])!=2)
                throw new InvalidOperationException("A running virtual machine is required.");
            string id=guid.ToString("D");
            if(Id!=null && (Id!=id || !Same(computer,vm)))
                throw new InvalidOperationException("The virtual machine changed. Reconnect.");
            keys=Device(vm,"Msvm_Keyboard");
            pointer=Device(vm,"Msvm_SyntheticMouse");
            if(Id!=null && (!Same(keyboard,keys) || !Same(mouse,pointer)))
                throw new InvalidOperationException("Virtual input devices changed. Reconnect.");
            if(Id==null) {
                Id=id;
                computer=vm; keyboard=keys; mouse=pointer;
                vm=null; keys=null; pointer=null;
            }
        } catch { Dispose(); throw; }
        finally {
            if(pointer!=null)pointer.Dispose();
            if(keys!=null)keys.Dispose();
            if(vm!=null)vm.Dispose();
        }
    }

    static ManagementBaseObject Invoke(ManagementObject target,string method,ManagementBaseObject input) {
        var output=target.InvokeMethod(method,input,null);
        if(output==null)throw new InvalidOperationException("No response from Hyper-V "+method+".");
        try {
            var code=output["ReturnValue"];
            if(code==null || Convert.ToUInt32(code)!=0)
                throw new InvalidOperationException("Hyper-V "+method+" did not confirm success ("+code+").");
            return output;
        } catch { output.Dispose(); throw; }
    }
    static void Send(ManagementObject device,string method,string parameter,object value) {
        using(var input=device.GetMethodParameters(method)) {
            input[parameter]=value;
            Invoke(device,method,input).Dispose();
        }
    }
    static bool Modifier(int key) {
        return key==16 || key==17 || key==18 || key==91 || key==92 || (key>=160 && key<=165);
    }
    internal void Key(int[] codes) {
        if(disposed)throw new ObjectDisposedException("VmConsole");
        if(codes==null || codes.Length==0 || codes.Length>5)throw new ArgumentException("Invalid key combination.");
        for(int i=0;i<codes.Length;i++)
            if(codes[i]<1 || codes[i]>254 || (i<codes.Length-1 && !Modifier(codes[i])) || Array.IndexOf(codes,codes[i])!=i)
                throw new ArgumentException("Invalid virtual key or modifier.");
        Chord(codes,0);
    }
    void Chord(int[] codes,int index) {
        uint key=(uint)codes[index];
        if(index==codes.Length-1) {Send(keyboard,"TypeKey","keyCode",key);return;}
        Send(keyboard,"PressKey","keyCode",key);
        // Nested finally blocks also attempt every outer release if an inner release fails.
        try {Chord(codes,index+1);}
        finally {Send(keyboard,"ReleaseKey","keyCode",key);}
    }
    internal void TypeText(string text) {
        if(disposed)throw new ObjectDisposedException("VmConsole");
        if(String.IsNullOrEmpty(text) || text.Length>100 || text.IndexOf('\0')>=0)
            throw new ArgumentException("Expected 1 to 100 UTF-16 units.");
        new UTF8Encoding(false,true).GetByteCount(text);
        Send(keyboard,"TypeText","asciiText",text);
    }
    internal void Pointer(int x,int y,bool click) {
        if(disposed)throw new ObjectDisposedException("VmConsole");
        if(x<0 || x>=Width || y<0 || y>=Height)throw new ArgumentOutOfRangeException("coordinates");
        using(var display=Device(computer,"Msvm_SyntheticDisplayController"))
        using(var head=One(display.GetRelated("Msvm_VideoHead","Msvm_VideoHeadOnController",
            null,null,"Dependent","Antecedent",false,null),"active video head",
            h=>Convert.ToInt32(h["CurrentHorizontalResolution"])>0 && Convert.ToInt32(h["CurrentVerticalResolution"])>0))
        using(var input=mouse.GetMethodParameters("SetAbsolutePosition")) {
            // SetAbsolutePosition expects guest pixels, not the host's VMConnect bounds.
            int width=Convert.ToInt32(head["CurrentHorizontalResolution"]);
            int height=Convert.ToInt32(head["CurrentVerticalResolution"]);
            input["horizontalPosition"]=(int)Math.Round((double)x*(width-1)/(Width-1));
            input["verticalPosition"]=(int)Math.Round((double)y*(height-1)/(Height-1));
            Invoke(mouse,"SetAbsolutePosition",input).Dispose();
        }
        if(click)Send(mouse,"ClickButton","buttonIndex",1u);
    }
    internal byte[] Frame() {
        if(disposed)throw new ObjectDisposedException("VmConsole");
        using(var settings=One(computer.GetRelated("Msvm_VirtualSystemSettingData","Msvm_SettingsDefineState",
            null,null,"SettingData","ManagedElement",false,null),"current VM configuration",m=>true))
        using(var service=Find("SELECT * FROM Msvm_VirtualSystemManagementService","management service",m=>true))
        using(var input=service.GetMethodParameters("GetVirtualSystemThumbnailImage")) {
            input["TargetSystem"]=settings.Path.Path;
            input["WidthPixels"]=(ushort)Width;
            input["HeightPixels"]=(ushort)Height;
            using(var output=Invoke(service,"GetVirtualSystemThumbnailImage",input)) {
                var image=output["ImageData"] as byte[];
                if(image==null || image.Length==0)throw new InvalidOperationException("Empty Hyper-V frame.");
                return image;
            }
        }
    }
    public void Dispose() {
        if(disposed)return;
        disposed=true;
        if(mouse!=null)mouse.Dispose();
        if(keyboard!=null)keyboard.Dispose();
        if(computer!=null)computer.Dispose();
    }
}
