using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;

// A visible, explicitly approved console. Only the official Skydive composer needs
// the higher integrity level. No file paths, shell commands or arbitrary window IDs.
internal static class Session {
    static readonly LocalChannel Channel=new LocalChannel("SkydiveCLI");
    internal static string Exchange(string request,int connectMs=300) {
        return Channel.Exchange(request,connectMs);
    }
    internal static bool ValidRequest(string text) {
        if(String.IsNullOrWhiteSpace(text) || text.Length>1500 || text.Any(Char.IsControl) ||
           text.Contains('\u2028') || text.Contains('\u2029'))return false;
        const string marker=" Finish by setting the task title to exactly 'OK ";
        int start=text.LastIndexOf(marker,StringComparison.Ordinal);
        if(start<1 || start>1024)return false;
        int end=text.LastIndexOf("'. Use the task title only.",StringComparison.Ordinal);
        if(end<start+16)return false;
        string tag=text.Substring(end-16,16);
        if(!System.Text.RegularExpressions.Regex.IsMatch(tag,@"\A[A-F0-9]{16}\z"))return false;
        string prefix=text.Substring(0,start);
        return text==Ticket.Request(prefix,false,"text",tag) || text==Ticket.Request(prefix,true,"text",tag);
    }
    static string Handle(string operation) {
        if(operation=="ping")return "online";
        if(operation=="stop")return "stopping";
        bool send=operation.StartsWith("enter ",StringComparison.Ordinal);
        if(operation!="probe" && operation!="reveal" && !(send && ValidRequest(operation.Substring(6))))return "error "+Messages.Pick("지원하지 않는 요청입니다.","Unsupported request.");
        int pid=Native.ClientPid();
        if(pid==0)return "closed";
        if(!Native.HasDesktop() || Native.UIAccess(pid)!=true)return "access_denied";
        var client=new Client(pid);
        if(send) {
            try { client.Enter(operation.Substring(6)); }
            catch(NotSentException ex){return "unsent "+ex.Message;}
            return "sent";
        }
        if(operation=="reveal")client.RevealDraft();
        return Describe(client.Read());
    }
    // Return classifications only. Never send editor or label contents over the pipe.
    internal static string Describe(Snapshot s) {
        string state=s.Ready ? (s.HasEditor?"editor":"ready") : s.State=="idle" && !s.HasDraft?"unknown":s.State;
        return String.Join("|",state,s.EditorText,s.SavedLabel,s.VoiceError?"voice_error":"none");
    }
    internal static Snapshot Probe() {
        string reply=Exchange("probe");
        if(reply==null)return null;
        if(reply=="closed" || reply=="access_denied")return new Snapshot {State=reply,ViaSession=true,Blocked=reply=="access_denied"};
        var parts=reply.Split('|');
        if(parts.Length!=4)throw new IOException(Messages.Pick("세션 상태를 확인할 수 없습니다.","Unexpected session status."));
        string state=parts[0];
        bool ready=state=="editor" || state=="ready";
        return new Snapshot {State=ready?"idle":state,ViaSession=true,EditorText=parts[1],SavedLabel=parts[2],
            VoiceError=parts[3]=="voice_error",SessionReady=ready,HasEditor=parts[1]!="absent",Stopped=state=="active",
            Working=state=="working",Setup=state=="setup_required",Blocked=state=="access_denied"};
    }
    internal static void Enter(string text) {
        string reply=ValidRequest(text)?Exchange("enter "+text,1500):null;
        if(reply!=null && reply.StartsWith("unsent ",StringComparison.Ordinal))throw new NotSentException(reply.Substring(7));
        if(reply!="sent")
            throw new IOException(Messages.Pick("세션에서 전송을 확인하지 못했습니다. 재전송 전 작업 번호를 확인하세요.","Could not confirm submission. Check the task ID before resending."));
    }
    internal static void Serve(Func<string,string> handler,Func<bool> active) {
        Channel.Serve(handler,active);
    }
    internal static int Host() {
        using(var user=WindowsIdentity.GetCurrent())
            if(!new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator))
                throw new InvalidOperationException(Messages.Pick("세션은 skydive session start로 시작하세요.","Start a session with skydive session start."));
        if(!Native.HasDesktop())throw new IOException(Messages.Pick("데스크톱 잠금을 먼저 해제하세요.","Unlock the desktop first."));
        Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        Console.Title=Messages.Pick("Skydive CLI · 사용 중에는 닫지 마세요","Skydive CLI · Keep open while in use");
        Console.WriteLine(Messages.Pick("Skydive 사용 중에는 이 창을 열어 두세요. 작업이 모두 끝난 뒤에 닫으세요.","Keep this window open while using Skydive. Close it only after you finish all your tasks."));
        Console.WriteLine(Messages.Pick("창을 닫거나 PC를 잠그면 세션이 종료됩니다. 다음 세션을 시작할 때 Windows 승인이 다시 필요합니다.","Closing this window or locking your PC ends the session. Windows will ask for approval again next time."));
        Console.WriteLine(Messages.Pick("세션이 열려 있는 동안 같은 Windows 계정의 다른 프로그램도 이 CLI로 Skydive에 작업을 보낼 수 있습니다.","While this session is open, other programs running under the same Windows account can use this CLI to send tasks to Skydive."));
        Console.WriteLine(Messages.Pick("작업이 끝나면 터미널에서 skydive session stop으로 종료해도 됩니다.","When you finish, you can also run skydive session stop in a terminal."));
        Serve(Handle,Native.HasDesktop);
        return 0;
    }
    internal static bool Control(string action) {
        bool running=Exchange("ping",500)=="online";
        if(action=="start" && !running) {
            using(var host=Process.Start(new ProcessStartInfo(LocalChannel.Image,"session host") {
                Verb="runas",UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory,
                WindowStyle=ProcessWindowStyle.Normal
            })) {
                for(int i=0;i<30 && !host.HasExited;i++)
                    if(Exchange("ping",350)=="online")return true;
            }
            throw new IOException(Messages.Pick("승인 세션이 시작되지 않았습니다. 동일한 Windows 계정인지 확인하세요.","The approval session did not start. Check that both processes use the same Windows account."));
        }
        if(action=="stop" && running) {
            if(Exchange("stop",2000)!="stopping")throw new IOException(Messages.Pick("세션 종료를 확인하지 못했습니다.","Could not confirm that the session stopped."));
            return false;
        }
        return running;
    }
}
