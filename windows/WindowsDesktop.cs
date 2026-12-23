using System;
using System.Runtime.InteropServices;
using System.Text;

internal static class WindowsDesktop {
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr obj,int info,StringBuilder name,int size,out int needed);
    internal static bool Available() {
        if (!Environment.UserInteractive) return false;
        var h=OpenInputDesktop(0,false,1);
        if(h==IntPtr.Zero) return false;
        try {
            int n;
            var s=new StringBuilder(256);
            return GetUserObjectInformation(h,2,s,512,out n) && String.Equals(s.ToString(),"Default",StringComparison.OrdinalIgnoreCase);
        } finally { CloseDesktop(h); }
    }
}
