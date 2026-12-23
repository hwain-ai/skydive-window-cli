using System;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class Native {
    internal const string Package = "OpenAI.Codex_2p2nqsd0c76g0";
    // The Windows package, not the separate agent executable, supplies Skydive.
    internal const string TestedAppVersion = "26.1218.5643.0";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackageFullName(IntPtr process,ref uint count,StringBuilder fullName);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,[Out] IntPtr[] names,
        ref uint chars,IntPtr storage);
    internal static string ParseVersion(string fullName) {
        if(String.IsNullOrEmpty(fullName))return null;
        var fields=fullName.Split('_');
        Version version;
        if(fields.Length!=5 || fields[0]+"_"+fields[4]!=Package || fields[3]!="" ||
           !Version.TryParse(fields[1],out version) || version.Revision<0)return null;
        return version.ToString();
    }
    internal static string VersionState(string version) {
        return version==null?"unknown":version==TestedAppVersion?"tested":"changed";
    }
    internal static string AppVersion(int pid) {
        if(pid>0) {
            IntPtr handle=OpenProcess(0x1000,false,pid);
            if(handle==IntPtr.Zero)return null;
            try {
                var name=new StringBuilder(512);
                uint size=(uint)name.Capacity;
                return GetPackageFullName(handle,ref size,name)==0?ParseVersion(name.ToString()):null;
            } finally {CloseHandle(handle);}
        }
        // App closed: only inspect packages registered to this user. Never launch the app.
        uint count=0,chars=0;
        if(GetPackagesByPackageFamily(Package,ref count,null,ref chars,IntPtr.Zero)!=122 ||
            count==0 || count>256 || chars==0 || chars>65536)return null;
        var pointers=new IntPtr[count];
        var storage=Marshal.AllocHGlobal(checked((int)chars*2));
        try {
            if(GetPackagesByPackageFamily(Package,ref count,pointers,ref chars,storage)!=0)return null;
            string found=null;
            for(int i=0;i<count;i++) {
                var version=ParseVersion(Marshal.PtrToStringUni(pointers[i]));
                if(version==null)continue;
                if(found!=null && version!=found)return null;
                found=version;
            }
            return found;
        } finally {Marshal.FreeHGlobal(storage);}
    }
    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ActivationManager {
        void ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id,
            [MarshalAs(UnmanagedType.LPWStr)] string arguments,uint options,out uint pid);
    }
    internal static void Launch() {
        if (!HasDesktop()) throw new InvalidOperationException(Messages.Pick("잠금이 해제된 Windows 바탕 화면이 필요합니다.","Unlock the Windows desktop first."));
        if (ClientPid()!=0) return;
        var type=Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"),true);
        var manager=(ActivationManager)Activator.CreateInstance(type);
        try {
            uint activated;
            manager.ActivateApplication(Package+"!Skydive",null,0,out activated);
        } finally { Marshal.ReleaseComObject(manager); }
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo {
        public int size, flags;
        public IntPtr active, focus, capture, menuOwner, moveSize, caret;
        public Rect caretBounds;
    }
    internal delegate bool Visit(IntPtr hwnd,IntPtr p);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetPackageFamilyName(IntPtr p,ref uint sz,StringBuilder name);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p,int access,out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr t,int cls,out int value,int size,out int length);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit v,IntPtr p);

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int size);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr obj,int info,StringBuilder name,int size,out int needed);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Rect bounds);

    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid,ref GuiInfo info);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr key,IntPtr flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int result,int size);

    internal static int Pid(IntPtr h) { int id; GetWindowThreadProcessId(h,out id); return id; }
    internal static string Title(IntPtr h) { var s=new StringBuilder(512); GetWindowText(h,s,512); return s.ToString(); }
    internal static string Class(IntPtr h) { var s=new StringBuilder(256); GetClassName(h,s,256); return s.ToString(); }
    internal static bool HasDesktop() {
        if (!Environment.UserInteractive) return false;
        var h=OpenInputDesktop(0,false,1);
        if(h==IntPtr.Zero) return false;
        try {
            int n;
            var s=new StringBuilder(256);
            return GetUserObjectInformation(h,2,s,512,out n) && String.Equals(s.ToString(),"Default",StringComparison.OrdinalIgnoreCase);
        } finally { CloseDesktop(h); }
    }
    internal static bool IsOfficial(int pid) {
        IntPtr p=OpenProcess(0x1000,false,pid);
        if(p==IntPtr.Zero) return false;
        try {
            var name=new StringBuilder(256); uint n=256;
            return GetPackageFamilyName(p,ref n,name)==0 && name.ToString()==Package;
        } finally { CloseHandle(p); }
    }
    internal static bool? UIAccess(int pid) {
        IntPtr p=OpenProcess(0x1000,false,pid), token=IntPtr.Zero;
        if(p==IntPtr.Zero) return null;
        try {
            int value, length;
            if(!OpenProcessToken(p,8,out token) || !GetTokenInformation(token,26,out value,4,out length)) return null;
            return value==1;
        } finally { if(token!=IntPtr.Zero) CloseHandle(token); CloseHandle(p); }
    }
    internal static int ClientPid() {
        int session=Process.GetCurrentProcess().SessionId;
        var ids=new List<int>();
        foreach (var p in Process.GetProcessesByName("Skydive")) using(p) {
            try { if (IsOfficial(p.Id) && p.SessionId==session) ids.Add(p.Id); }
            catch (InvalidOperationException) { }
        }
        if (ids.Count>1) throw new InvalidOperationException(Messages.Pick("실행 중인 Skydive가 여러 개입니다.","Multiple instances of Skydive are running."));
        return ids.Count==0 ? 0 : ids[0];
    }
    internal static List<IntPtr> Windows(int pid) {
        var result=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr arg){
            if((pid==0 || Pid(h)==pid) && IsWindowVisible(h) && !IsIconic(h)) {
                int cloaked;
                if(DwmGetWindowAttribute(h,14,out cloaked,4)!=0 || cloaked==0) result.Add(h);
            }
            return true;
        },IntPtr.Zero);
        return result;
    }

    // Never send a global key. Recheck the foreground app and its focused child.
    internal static bool Submit(int pid, IntPtr root) {
        int owner;
        var info=new GuiInfo {size=Marshal.SizeOf(typeof(GuiInfo))};
        var fg=GetForegroundWindow();
        var thread=GetWindowThreadProcessId(fg,out owner);
        if(owner!=pid || fg!=root || !IsOfficial(pid) || !GetGUIThreadInfo(thread,ref info) ||
            info.focus==IntPtr.Zero || Pid(info.focus)!=pid || info.menuOwner!=IntPtr.Zero) return false;
        foreach(int key in new int[]{16,17,18,91,92}) if (GetAsyncKeyState(key)<0) return false;
        if(!PostMessage(info.focus,0x100,(IntPtr)13,(IntPtr)0x001C0001)) return false;
        PostMessage(info.focus,0x101,(IntPtr)13,(IntPtr)0xC01C0001L);
        return true;
    }
}
