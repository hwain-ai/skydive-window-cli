using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
public sealed class ImportUI : ITypeLibImporterNotifySink {
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("oleaut32.dll", CharSet=CharSet.Unicode, PreserveSig=false)]
    private static extern void LoadTypeLibEx(string path, int kind, [MarshalAs(UnmanagedType.Interface)] out object library);
    public void ReportEvent(ImporterEventKind kind, int code, string text) {
        if (kind == ImporterEventKind.ERROR_REFTOINVALIDTYPELIB) Console.WriteLine(text);
    }
    public Assembly ResolveRef(object other) {throw new InvalidOperationException("Unexpected COM library reference");}
    public static void Main() {
        object library;
        LoadTypeLibEx(Path.Combine(Environment.SystemDirectory,"UIAutomationCore.dll"),2,out library);
        var output = "UIANative.dll";
        var imported = new TypeLibConverter().ConvertTypeLibToAssembly(library, output, TypeLibImporterFlags.ImportAsX64, new ImportUI(), null, null, "UIA", null);
        imported.Save(output, PortableExecutableKinds.PE32Plus, ImageFileMachine.AMD64);
    }
}
