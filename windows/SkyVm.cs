using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;

[assembly:System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]

internal static class SkyVm {
    const string Version="0.1.0";
    static int Print(object value,int code=0) {
        Console.WriteLine(new JavaScriptSerializer().Serialize(value));
        return code;
    }
    internal static LocalChannel Channel(string name) {
        // VM names stay out of Windows object names. The authority is the GUID held by the host.
        using(var hash=SHA256.Create()) {
            byte[] digest=hash.ComputeHash(Encoding.UTF8.GetBytes(name.ToUpperInvariant()));
            return new LocalChannel("SkyVM-"+BitConverter.ToString(digest).Replace("-",""),2*1024*1024+512);
        }
    }
    static int Host(string name,LocalChannel channel) {
        using(var identity=WindowsIdentity.GetCurrent())
            if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                throw new InvalidOperationException(Messages.Pick("skyvm VM이름 start로 시작하세요.","Use skyvm VM_NAME start."));
        if(!WindowsDesktop.Available())throw new IOException(Messages.Pick("잠금이 해제된 화면이 필요합니다.","Unlock the Windows desktop first."));
        using(var vm=new VmConsole(name)) {
            Console.Title="SkyVM | "+name+Messages.Pick(" | 사용 중 닫지 마세요"," | Keep open during work");
            Console.WriteLine("Hyper-V   "+name+"   "+vm.Id);
            Console.WriteLine(Messages.Pick("이 VM의 화면 보기와 키보드, 마우스 제어가 허용되었습니다. 사용 중에는 이 창을 열어 두세요.",
                "Screen, keyboard and mouse access is active for this VM. Keep this window open during work."));
            Console.WriteLine(Messages.Pick("같은 Windows 로그인 세션의 다른 프로그램도 이 도구로 VM을 조작할 수 있습니다.",
                "Other programs in the same Windows login session can use this tool to control the VM."));
            Console.WriteLine(Messages.Pick("작업을 마치면 창을 닫거나 아래 명령으로 종료하세요.","When finished, close this window or run:"));
            Console.WriteLine("skyvm \""+name+"\" stop");
            string session=Guid.NewGuid().ToString("N");
            int sequence=0;
            bool valid=true;
            channel.Serve(wire=>{
                var cmd=VmCommand.Parse(wire.Split('\t'));
                string payload="";
                if(cmd.Action!="stop") {
                    try {vm.Verify();}
                    catch {valid=false;throw;}
                    if(!WindowsDesktop.Available()){valid=false;throw new IOException("Desktop unavailable.");}
                }
                switch(cmd.Action) {
                    case "status": case "stop":break;
                    case "frame":payload=Convert.ToBase64String(vm.Frame());break;
                    case "key":vm.Key(cmd.Keys);break;
                    case "type":vm.TypeText(cmd.Text);break;
                    case "move":case "click":vm.Pointer(cmd.X,cmd.Y,cmd.Action=="click");break;
                    default:throw new ArgumentException("Unknown VM command.");
                }
                if(cmd.IsInput)sequence++;
                return String.Join("|",vm.Id,session,sequence.ToString(CultureInfo.InvariantCulture),cmd.Action,payload);
            },()=>valid && WindowsDesktop.Available());
        }
        return 0;
    }
    static string Start(string name,LocalChannel channel) {
        string result=channel.Exchange("status",1200);
        if(result!=null)return result;
        using(var host=Process.Start(new ProcessStartInfo(LocalChannel.Image,"\""+name+"\" --host") {
            Verb="runas",UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Normal
        })) {
            for(int i=0;i<40 && !host.HasExited;i++) {
                result=channel.Exchange("status",400);
                if(result!=null)return result;
            }
        }
        throw new IOException(Messages.Pick("세션을 확인할 수 없습니다. VM 이름, 실행 상태 및 Windows 승인을 확인하세요.",
            "Could not verify the session. Check the running VM name, permissions and Windows approval."));
    }
    // Image conversion and disk I/O run in the calling process, never in the approval console.
    static string Save(string encoded) {
        var png=VmImage.Png(Convert.FromBase64String(encoded));
        string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!Path.IsPathRooted(root))throw new IOException("Local app data is unavailable.");
        string dir=Path.Combine(root,"SkyVM");
        Directory.CreateDirectory(dir);
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked frame folders are unsupported.");
        string path=Path.Combine(dir,"frame-"+Guid.NewGuid().ToString("N")+".png");
        using(var stream=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))stream.Write(png,0,png.Length);
        return path;
    }
    internal static int Report(string name,string action,string reply) {
        if(reply==null) {
            bool query=action=="status";
            return Print(new {ok=query,vm=name,state="unavailable",active=false,retryable=false,
                hint=Messages.Pick("승인 창이 닫혔거나 사용 중입니다. 같은 실행 파일로 status를 확인하세요.",
                    "The session is closed or busy. Check status using the same executable.")},query?0:1);
        }
        var fields=reply.Split('|');
        Guid id,session;
        int count;
        if(fields.Length!=5 || !Guid.TryParseExact(fields[0],"D",out id) || !Guid.TryParseExact(fields[1],"N",out session) ||
            !Int32.TryParse(fields[2],NumberStyles.None,CultureInfo.InvariantCulture,out count) ||
            fields[3]!=(action=="start"?"status":action) || (action=="frame")!=(fields[4].Length>0))
            throw new InvalidDataException("Unexpected VM session response.");
        if(action=="frame")return Print(new {ok=true,vm=name,vm_id=id,session=fields[1],inputs=count,state="frame_ready",
            width=1024,height=768,path=Save(fields[4])});
        bool active=action!="stop";
        return Print(new {ok=true,vm=name,vm_id=id,session=fields[1],inputs=count,active=active,action=action,
            state=!active?"stopped":fields[3]=="status"?"ready":"sent"});
    }
    [MTAThread]
    public static int Main(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);
        bool input=false;
        try {
            if(args.Length==1 && args[0]=="--version")return Print(new {version=Version});
            if(args.Length==0 || (args.Length==1 && (args[0]=="--help" || args[0]=="help")))
                return Print(new {usage="skyvm VM_NAME start | status | stop | frame | key CHORD | type TEXT | move X Y | click X Y",
                    hint=Messages.Pick("실행 중인 로컬 Hyper-V VM 전용입니다. 사용 중에는 승인 창을 열어 두세요.",
                        "For a running local Hyper-V VM. Keep the approval window open while in use.")});
            if(args.Length<2 || !VmCommand.ValidName(args[0]))throw new ArgumentException("skyvm VM_NAME ACTION");
            string name=args[0];
            var channel=Channel(name);
            if(args.Length==2 && args[1]=="--host")return Host(name,channel);
            if(args.Length==2 && args[1]=="start")return Report(name,"start",Start(name,channel));
            var cmd=VmCommand.Parse(args.Skip(1).ToArray());
            input=cmd.IsInput;
            return Report(name,cmd.Action,channel.Exchange(cmd.Wire,1500));
        } catch(Exception ex) {
            return Print(new {ok=false,state=input?"unconfirmed":"error",retryable=false,error=ex.Message},input?2:1);
        }
    }
}
