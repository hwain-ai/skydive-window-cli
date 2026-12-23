using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class AgentTests {
    static int count;
    static int lastSize;
    static void Check(bool condition,string label) {
        if(!condition)throw new Exception("AgentTests "+label);
        count++;
    }
    static Options Args(params string[] args) { return Options.Parse(args,null); }
    static void Bad(params string[] args) {
        try { Args(args); }
        catch(ArgumentException) {count++;return;}
        throw new Exception("accepted "+String.Join(" ",args));
    }
    static Dictionary<string,object> Capture(Func<int> run,int code) {
        var original=Console.Out;
        var output=new StringWriter();
        try {Console.SetOut(output);Check(run()==code,"exit code");}
        finally {Console.SetOut(original);}
        lastSize=System.Text.Encoding.UTF8.GetByteCount(output.ToString().TrimEnd());
        return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(output.ToString());
    }
    static void TestArgs() {
        var package="OpenAI.Codex_"+Native.TestedAppVersion+"_x64__2p2nqsd0c76g0";
        Check(Native.VersionState(Native.ParseVersion(package))=="tested","known app version");
        Check(Native.VersionState(Native.ParseVersion(package.Replace(Native.TestedAppVersion,"99.1.2.3")))=="changed","new app version");
        Check(Native.VersionState(Native.ParseVersion(null))=="unknown","no app");
        Check(Native.ParseVersion(package.Replace("x64__","x64_ko_"))==null,"skip language resources");
        Check(Native.ParseVersion(package.Replace("Codex","Wrong"))==null && Native.ParseVersion("bad")==null,"reject unrelated package");
        Check(Args("run","-").Value=="-","literal");
        Check(Args("run","--","--text").Value=="--text","dash task");
        Check(Args("run","--url","주소").Url,"url");
        Check(Args("run","--launch","x").Launch && Args("--check","--json").Check,"startup");
        Check(Args("send","x").Timeout==8 && Args("wait","ZK123456").Timeout==90,"legacy timeouts");
        Check(Args("run","--timeout","150","x").Timeout==150,"timeout");
        Check(Args("run","--dry-run","x").DryRun,"preview");
        Check(Args("frame","chrome","--format","lines","x").Target=="chrome","window");
        Check(Args("frame","vmconnect","--capture-only").CaptureOnly,"window without a submission");
        Check(Args("frame","--capture-only","--dry-run","hwnd:1234").Target=="hwnd:1234","capture preview");
        Bad("frame","--capture-only","screen");Bad("frame","--capture-only");
        Bad("frame","chrome","x","--capture-only");Bad("run","--capture-only","chrome");
        foreach(var x in new[]{"--launch","--stdin","--url"})Bad("frame","chrome","--capture-only",x);
        foreach(var x in new[]{"--file","--plan","--timeout","--format"})Bad("frame","chrome","--capture-only",x,x=="--timeout"?"120":"text");
        var opt=Options.Parse(new[]{"send","--format","json","--compact","--stdin"},new StringReader("첫 줄\r\n두번째\t줄\n"));
        Check(opt.Compact && opt.Format=="json" && opt.Value=="첫 줄 두번째 줄","stdin");
        Check(Options.Parse(new[]{"run","-"},new StringReader("한글")).Value=="한글","dash stdin");
        Check(Args("run","--format","lines","한글").Format=="lines","format");
        Bad("run","--launch","--dry-run","x");
        Bad("run","--url","--format","json","x");
        Bad("run","--stdin");Bad("run","--stdin","task");
        Bad("run","--timeout","-1","x"); Bad("send","--timeout","3601","x");
        Bad("run","--format","json","--format","json","x");
        Bad("run","--unsafe","x"); Bad("run","--format","json");
        Bad("run","--url","--url","x");Bad("run","a","b");
        Bad("wait","--launch","ZK123456");Bad("result","--format","lines","ZK123456");
        Bad("status","--dry-run"); Bad("open","--stdin");Bad("oops","x");
        Check(Client.Editor(50004,"","컴퓨터 제어") && Client.IsSetup("Skydive 설정"),"Korean UI");
    }
    static void TestReplies() {
        const string tag="A1B2C3D4E5F67890";
        var request=Ticket.Request("테이블 1행",false,"json",tag);
        Check(request.Contains("compact JSON object") && request.Contains(tag),"json instructions");
        Check(Ticket.Request("테스트",true,"text",tag).Contains("<original URL>"),"url instructions");
        var t=new Ticket { Id="ZK123456", Before=1, Profile="mock", Tag=tag, Format="json", RequestHash=Ticket.Hash(request) };
        var row=new TaskRow {id=2,source="typed",request=request,submission_id=Guid.NewGuid().ToString(),state="working"};
        Func<List<TaskRow>> read=()=>new List<TaskRow>{row};
        int reads=0;
        Check(Program.ConfirmReceipt(t,()=>++reads==1?new List<TaskRow>():read(),1000) && reads==2,"delayed receipt, read only");
        Check(!Program.ConfirmReceipt(t,()=>new List<TaskRow>(),0),"unconfirmed receipt");
        var send=Args("send","--format","json","테이블 1행");
        var result=Args("result","ZK123456");
        var wait=Args("wait","--compact","ZK123456");
        Ticket.EnsureRoot();
        try {
            t.Save(true);
            var ack=Capture(()=>Program.Poll(send,t,read,null),0);
            Check((string)ack["state"]=="submitted" && (bool)ack["submitted"],"dispatch acknowledged");
            var saved=Ticket.Load(t.Id);
            Check(saved.Format=="json" && saved.Row==2 && saved.Submission==row.submission_id,"encrypted ticket");
            var pending=Capture(()=>Program.Poll(result,saved,read,null),2);
            Check((string)pending["state"]=="pending" && !(bool)pending["retryable"],"no auto retry");
            row.state="done";row.title="OK {\"name\":\"한글\",\"id\":\"001\"} "+tag;
            var compact=Capture(()=>Program.Poll(wait,saved,read,null),0);
            int compactBytes=lastSize;
            Check((string)compact["state"]=="result" && (string)((Dictionary<string,object>)compact["data"])["id"]=="001" &&
                !compact.ContainsKey("text") && compact.Count==3,"compact does not duplicate text");
            var full=Capture(()=>Program.Poll(result,saved,read,null),0);
            Console.WriteLine("Same mock JSON reply, UTF-8 excluding newline: full {0} bytes, compact {1} bytes.",lastSize,compactBytes);
            Check(compactBytes<lastSize && (string)((Dictionary<string,object>)full["data"])["name"]==
                (string)((Dictionary<string,object>)compact["data"])["name"],"same decoded Korean name in compact output");
            Check((bool)full["request_matched"] && full.ContainsKey("text") && full.ContainsKey("data"),"verbose json");
            row.title="OK {\"key\":1,\"key\":2} "+tag;
            var invalid=Capture(()=>Program.Poll(result,saved,read,null),2);
            Check((string)invalid["state"]=="invalid_response" && (bool)invalid["submitted"] && !(bool)invalid["retryable"],"bad response");
            row.title="NO busy "+tag;
            var failed=Capture(()=>Program.Poll(wait,saved,read,null),2);
            Check((string)failed["state"]=="failed" && (string)failed["text"]=="busy","failure preserved");
            saved.Format="lines";row.title="OK [\"가\",\"나\"] "+tag;
            var lines=Capture(()=>Program.Poll(result,saved,read,null),0);
            Check((string)lines["text"]=="가\n나","lines");
            saved.Format=null;row.title="OK 기존 텍스트 "+tag;
            var legacy=Capture(()=>Program.Poll(result,saved,read,null),0);
            Check((string)legacy["text"]=="기존 텍스트","old ticket without format");
            string text;
            saved.Url=true;row.title="OK https://example.invalid/a%GG "+tag;
            Check(saved.Decode(row,out text)=="unverified","bad percent");
            row.state="interrupted";Check(saved.Decode(row,out text)=="failed","interrupted");
        } finally {
            File.Delete(Ticket.FileName(t.Id));
            Directory.Delete(Ticket.Root,false);
        }
    }
    static void TestSession() {
        foreach(string value in new[]{""," ","\r\n\t","\u200B","\uFEFF","\u200B \u200B"})
            Check(Client.Empty(value) && !new Snapshot {EditorText=Client.TextKind(value)}.HasDraft,"blank composer");
        Check(!Client.Empty(null) && !Client.Empty(" x ") && !Client.Empty("\u200B가"),"require readable empty value");
        Check(new Snapshot {SavedLabel=Client.TextKind("saved"),EditorText="empty"}.HasDraft,"protect saved text");
        Check(new Snapshot {EditorText="text",SavedLabel="blank"}.HasDraft,"protect editor contents");
        Check(Client.VoiceMessage("Couldn’t start voice") && !Client.VoiceMessage("draft"),"voice warning");
        Check(Session.Describe(new Snapshot {State="idle",SessionReady=true,HasEditor=true,EditorText="blank",SavedLabel="empty",VoiceError=true})
            =="editor|blank|empty|voice_error","diagnostics contain classifications only");
        var collapsed=new Snapshot {State="idle",SessionReady=true,SavedLabel=Client.TextKind(" "),VoiceError=true};
        Check(collapsed.Ready && Session.Describe(collapsed)=="ready|absent|blank|voice_error",
            "a blank saved label and a separate voice warning do not block text tasks");
        collapsed.SavedLabel=Client.TextKind("내 초안");
        Check(!collapsed.Ready && collapsed.HasDraft && !Session.Describe(collapsed).Contains("내 초안"),
            "preserve real text without returning it");
        Check(Args("session","start").Value=="start" && Args("session","status").Value=="status","session commands");
        Bad("session","restart");Bad("session","start","extra");
        string prompt=Ticket.Request("첫 질문",false,"json","FEDCBA9876543210");
        Check(Session.ValidRequest(prompt) && Session.ValidRequest(Ticket.Request("링크",true,"text","1111222233334444")),"allowed composer requests");
        Check(!Session.ValidRequest("arbitrary") && !Session.ValidRequest(prompt+"\n") && !Session.ValidRequest("a\n"+prompt),"reject invalid messages");
        Check(!Session.ValidRequest(new string('a',1600)+prompt),"session length cap");
        int deliveries=0;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var fixture=System.Threading.Tasks.Task.Run(()=>Session.Serve(message=>{
            if(message=="ping")return "online";
            if(message=="probe")return "editor|empty|absent|none";
            if(message=="enter "+Ticket.Request("blocked",false,"text","1111222233334444"))return "unsent rejected";
            if(message=="stop")return "stopping";
            if(message!="enter "+prompt)throw new IOException("bad fixture payload");
            deliveries++;
            return "sent";
        },()=>timer.Elapsed.TotalSeconds<15));
        try {
            Check(Session.Exchange("ping",3000)=="online","test session available");
            var probe=Session.Probe();
            Check(probe!=null && probe.Ready && probe.ViaSession && probe.HasEditor,"probe");
            try {Session.Enter(Ticket.Request("blocked",false,"text","1111222233334444"));throw new Exception("missing refusal");}
            catch(NotSentException ex){Check(ex.Message=="rejected","confirmed pre-entry refusal");}
            Session.Enter(prompt);Session.Enter(prompt);
            Check(Session.Exchange("stop")=="stopping","stop");
            Check(fixture.Wait(3000) && deliveries==2,"one test session, two sends");
            Check(Session.Exchange("ping",100)==null,"session stopped");
        } finally {if(fixture.IsFaulted)throw fixture.Exception.GetBaseException();}
    }
    public static int Main() {
        TestArgs();
        PayloadFileTests.Run();
        ReplyFormatTests.Run();
        WindowFrameTests.Run();
        TestReplies();
        try {TestSession();}
        catch(Exception ex) { Console.Error.WriteLine("Session test: "+ex.GetType().Name+" "+ex.Message); return 1; }
        Console.WriteLine(count+" agent checks plus file, plan, JSON and window suites passed. No live request or capture.");
        return 0;
    }
}
