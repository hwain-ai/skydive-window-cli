using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class Program {
    const string Version="0.5.2";
    const string Source="skydive_task_title";
    static readonly Stopwatch clock=Stopwatch.StartNew();
    static Options options;
    static string currentId;
    // null means a submission is possible but no matching record has been seen.
    static bool? submitted=false;
    static void Mark(string stage) {
        if(options!=null && options.Timing)Console.Error.WriteLine(stage+"_ms="+clock.ElapsedMilliseconds);
    }

    static int Print(object payload,int code=0) {
        Mark("elapsed");
        Console.WriteLine(new JavaScriptSerializer().Serialize(payload));
        return code;
    }
    static int Fail(string message,string kind="error",bool retryable=false) {
        return Print(new { ok=false,state=currentId==null?kind:"unconfirmed",kind=kind,
            id=currentId,submitted=submitted,retryable=retryable,error=message,elapsed_ms=clock.ElapsedMilliseconds },
            currentId==null ? 1 : 2);
    }
    internal static string Validate(string[] args) {
        try { Options.Parse(args,null);return null; }
        catch(ArgumentException ex) { return ex.Message; }
    }

    sealed class Readiness {
        internal int Pid;
        internal string AppVersion;
        internal bool? Access;
        internal bool Store, Desktop;
        internal string StoreError;
        internal Snapshot UI;
        internal bool Ready { get {return Store && UI.Ready && Access==true && Desktop;} }
        internal string Reason {
            get {
                if(Pid==0)return "closed";
                if(UI.Setup)return "setup_required";
                if(!Desktop)return "locked";
                if(UI.Blocked || Access!=true)return "access_denied";
                if(UI.HasDraft)return "draft";
                if(UI.Working || UI.Stopped)return "busy";
                if(!Store)return "result_store";
                return Ready?"ready":"composer";
            }
        }
        internal string Hint {
            get {
                switch(Reason) {
                    case "closed":return Messages.Pick("Skydive가 닫혀 있습니다. skydive open으로 열 수 있습니다.","Skydive is closed. Run skydive open to start it.");
                    case "setup_required":return Messages.Pick("공식 앱에서 Skydive 초기 설정을 완료하세요.","Finish Skydive setup in the official app.");
                    case "locked":return Messages.Pick("잠금이 해제된 Windows 데스크톱이 필요합니다.","Unlock the Windows desktop first.");
                    case "access_denied":return Messages.Pick("입력창에 접근할 수 없습니다. 사용자가 skydive session start로 세션을 승인할 수 있습니다.","Cannot access the input field. You can approve a session with skydive session start.");
                    case "draft":return Messages.Pick("작성 중인 초안을 유지했습니다. 입력창이 비어 있어야 합니다.","Your draft was preserved. The input field must be empty.");
                    case "busy":return Messages.Pick("진행 중인 작업이 있습니다. 전송하지 않았습니다.","A task is already running. Nothing was sent.");
                    case "result_store":return StoreError;
                    case "composer":return Messages.Pick("Skydive의 컴퓨터 제어 입력창을 열고 상태를 확인하세요.","Open the Control computer field in Skydive and check the status again.");
                    default:return null;
                }
            }
        }
    }
    static Readiness Inspect(out TaskStore db) {
        db=null;
        var r=new Readiness();
        r.Pid=Native.ClientPid();
        r.AppVersion=Native.AppVersion(r.Pid);
        r.Desktop=Native.HasDesktop();
        if(r.Pid==0) r.UI=new Snapshot { State="closed" };
        else {
            r.Access=Native.UIAccess(r.Pid);
            r.UI=new Client(r.Pid).Read();
            if(r.UI.Blocked && r.Desktop && r.Access==true) r.UI=Session.Probe()??r.UI;
        }
        try { db=new TaskStore(TaskStore.Locate());r.Store=true; }
        catch(IOException ex) {r.StoreError=ex.Message;}
        catch(UnauthorizedAccessException) {r.StoreError=Messages.Pick("작업 기록을 읽을 권한이 없습니다.","Permission denied while reading task records.");}
        return r;
    }
    static Readiness InspectWhenReady(bool launch,out TaskStore db) {
        if(launch) Native.Launch();
        var timer=Stopwatch.StartNew();
        Readiness r;
        do {
            r=Inspect(out db);
            if(!launch || r.Ready || r.UI.Setup || r.UI.HasDraft || r.UI.Working || r.UI.Stopped ||
                r.UI.Blocked || !r.Desktop || timer.Elapsed.TotalSeconds>=12) return r;
            if(db!=null) db.Dispose();
            Thread.Sleep(300);
        } while(true);
    }
    static int Status(Readiness r) {
        bool required=options.Check || options.Command=="open";
        int code=required && !r.Ready ? 1 : 0;
        var versionState=Native.VersionState(r.AppVersion);
        if(options.Compact) return Print(new {ready=r.Ready,kind=r.Reason,hint=r.Hint,
            app_version=r.AppVersion,version_check=versionState},code);
        return Print(new {ok=r.Ready,ready=r.Ready,state=r.UI.State,kind=r.Reason,composer=r.UI.HasEditor,
            ui_access=r.Access,desktop=r.Desktop,draft=r.UI.HasDraft,result_store=r.Store,source=Source,
            editor_text=r.UI.EditorText,saved_label=r.UI.SavedLabel,voice_error=r.UI.VoiceError,
            app_version=r.AppVersion,version_check=versionState,tested_app_version=Native.TestedAppVersion,
            store_schema=r.Store?(int?)TaskStore.SupportedSchema:null,store_error=r.StoreError,
            via_session=r.UI.ViaSession,submitted=false,retryable=r.Reason=="busy",hint=r.Hint,version=Version},code);
    }

    // Only the explicit frame command can take a picture. A later result lookup never captures.
    static string Frame(string target,string id,Client client) {
        var timer=Stopwatch.StartNew();
        do {
            var ui=client==null?Session.Probe():client.Read();
            if(ui!=null && ui.State=="idle")return WindowFrame.Capture(target,id);
            Thread.Sleep(200);
        } while(timer.Elapsed.TotalSeconds<5);
        throw new IOException(Messages.Pick("대기 상태를 확인하지 못해 이미지를 저장하지 않았습니다.","Could not confirm that Skydive was idle. No image was saved."));
    }
    internal static int Finish(Options opt,Ticket t,string state,string raw,Client client) {
        string text=raw,format=t.Format??"text",warning=null;
        object data=null;
        string path=null;
        if(state=="result" && !ReplyFormat.TryParse(format,raw,out text,out data)) {
            state="invalid_response";
            warning=Messages.Pick("요청한 응답 형식과 일치하지 않습니다. 작업을 다시 보내지 마세요.","The reply does not match the requested format. Do not resend the task.");
        }
        if(state=="result" && opt.Command=="frame") {
            try {path=Frame(opt.Target,t.Id,client); state="frame_ready";}
            catch(Exception ex) { state="frame_failed";warning=ex.Message; }
        }
        bool success=state=="result" || state=="frame_ready";
        var reply=new Dictionary<string,object> {{"state",state},{"id",t.Id}};
        if(path!=null)reply.Add("path",path);
        if(data!=null)reply.Add("data",data);
        if(!(opt.Compact && data!=null && success))reply.Add("text",text);
        if(warning!=null)reply.Add("warning",warning);
        if(!opt.Compact || !success) {
            reply.Add("ok",success);reply.Add("task_id",t.Row);reply.Add("submission_id",t.Submission);
            reply.Add("source",Source);reply.Add("request_matched",true);reply.Add("format",format);
            reply.Add("submitted",true);reply.Add("retryable",false);reply.Add("elapsed_ms",clock.ElapsedMilliseconds);
        }
        return Print(reply,success?0:2);
    }
    // The desktop client can accept a task even if focus disappears before Enter returns.
    // Reconcile a missing acknowledgement by reading the same ticket, never by retyping.
    internal static bool ConfirmReceipt(Ticket ticket,Func<List<TaskRow>> read,int limitMs) {
        var timer=Stopwatch.StartNew();
        do {
            if(ticket.Match(read())!=null)return true;
            if(timer.ElapsedMilliseconds>=limitMs)return false;
            Thread.Sleep(150);
        } while(true);
    }
    internal static int Poll(Options opt,Ticket ticket,Func<List<TaskRow>> read,Client client) {
        var timer=Stopwatch.StartNew();
        var grace=new Stopwatch();
        do {
            var row=ticket.Match(read());
            if(row!=null) {
                submitted=true;
                if(ticket.Row==0) {
                    Mark("matched");
                    ticket.Row=row.id; ticket.Submission=row.submission_id; ticket.Save(false);
                }
            }
            string answer;
            string state=ticket.Decode(row,out answer);
            if(state=="result" || state=="failed") return Finish(opt,ticket,state,answer,client);
            if(opt.Command=="send" && row!=null && state=="pending")
                return Print(new {id=ticket.Id,state="submitted",task_id=row.id,submitted=true,retryable=false,elapsed_ms=clock.ElapsedMilliseconds});
            if(state=="unverified" && !grace.IsRunning) grace.Start();
            if(opt.Command=="result" || grace.ElapsedMilliseconds>2500 || timer.Elapsed.TotalSeconds>=opt.Timeout)
                return Print(new {id=ticket.Id,state=state=="pending" && opt.Command!="result"?"timeout":state,
                    submitted=submitted,retryable=false,elapsed_ms=clock.ElapsedMilliseconds,
                    warning=Messages.Pick("전송을 반복하지 마세요. 같은 ID로 result 또는 wait를 사용하세요. 대기 종료는 작업 취소가 아닙니다.","Do not resend. Use result or wait with the same ID. Ending the wait does not cancel the task.")},2);
            Thread.Sleep(250);
        } while(true);
    }
    static int Run(Options o) {
        if(o.Command=="--version") return Print(new {version=Version,upstream="0.3.0"});
        if(o.Command=="session") {
            if(o.Value=="host")return Session.Host();
            bool running=Session.Control(o.Value);
            return Print(new {state=running?"session_active":"session_closed",active=running,submitted=false});
        }
        if(o.Command=="help")return Print(new {
            usage="skydive status | --check | open | run TASK | send TASK | prepare TASK | wait ID | result ID | frame TARGET TASK | frame TARGET --capture-only",
            session="skydive session start | status | stop",
            options="--format text|json|lines | --url | --stdin | --file PATH | --plan PATH | --timeout 1..3600 | --compact | --timing | --launch | --dry-run",
            file=Messages.Pick("로컬 .txt/.md 원문은 경로만 전달합니다. 같은 PC의 메모장에서 열어 복사합니다.","Pass only a local .txt/.md path. Skydive opens the original in Notepad on the same PC."),
            plan=Messages.Pick("검토한 UTF-8 .md/.txt 절차와 작업 범위를 지정하세요. 짧으면 직접 전송하고 길면 메모장으로 읽도록 요청합니다.","Provide a reviewed UTF-8 .md/.txt procedure and a task scope. Short plans go inline. Skydive reads longer plans in Notepad."),
            frame=Messages.Pick("프로세스명, hwnd:12345 또는 screen(기본 모니터)을 지정하세요.","Use an explicit process name, hwnd:12345, or screen (primary display)."),
            capture_only=Messages.Pick("지정한 창만 PNG로 저장합니다. Skydive 작업을 보내지 않습니다.","Save one window as PNG without sending a Skydive task."),
            note=Messages.Pick("한 번에 한 작업만 보냅니다. --dry-run은 요청 미리보기입니다. Skydive는 실제 화면을 조작하며 요청과 답변이 앱에 남을 수 있습니다.","Send one task at a time. Use --dry-run to preview it. Skydive controls your desktop and may retain requests and replies.")
        });
        if(o.CaptureOnly) {
            if(o.DryRun)return Print(new {state="preview",submitted=false,command="frame",target=o.Target,capture_only=true});
            Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
            return Print(new {state="frame_ready",submitted=false,path=WindowFrame.CaptureOnly(o.Target)});
        }
        if(o.PlanMode!=null && !o.DryRun) Console.Error.WriteLine("plan_mode="+o.PlanMode);
        if(o.DryRun) return Print(new {state="preview",submitted=false,command=o.Command,format=o.Format,plan_mode=o.PlanMode,
            target=o.Target,timeout=o.Timeout,request=Ticket.Request(o.Value,o.Url,o.Format,"PREVIEW_ONLY")});
        if(o.Command=="status" || o.Command=="open" || o.Dispatch) Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        if(o.Command=="result" || o.Command=="wait") {
            currentId=o.Value;submitted=null;
            var t=Ticket.Load(o.Value);
            using(var db=new TaskStore(TaskStore.Locate()))return Poll(o,t,()=>db.Read(t),null);
        }
        TaskStore active;
        Readiness ready=null;
        if(o.Command=="prepare")active=new TaskStore(TaskStore.Locate());
        else ready=InspectWhenReady(o.Launch || o.Command=="open",out active);
        using(var db=active) {
            if(o.Command=="open" && ready.UI.SavedLabel=="text" && !ready.UI.HasEditor && ready.Desktop && ready.Access==true) {
                if(ready.UI.ViaSession) {
                    Session.Exchange("reveal");
                    ready.UI=Session.Probe()??ready.UI;
                } else {
                    var viewer=new Client(ready.Pid);
                    viewer.RevealDraft();
                    ready.UI=viewer.Read();
                }
            }
            if(o.Command=="status" || o.Command=="open") {
                if(db!=null)db.HighWater();
                return Status(ready);
            }
            if(o.Dispatch && ready.AppVersion!=Native.TestedAppVersion) {
                Console.Error.WriteLine(Messages.Pick("Skydive 앱 버전 확인 필요 ({0}). 검증 기준 {1}. skydive status에서 호환성을 확인하세요.",
                    "Check the Skydive app version ({0}). Tested with {1}. Run skydive status to check compatibility."),
                    ready.AppVersion??Messages.Pick("알 수 없음","unknown"),Native.TestedAppVersion);
            }
            if(o.Dispatch && !ready.Ready)return Fail(ready.Hint,ready.Reason,ready.Reason=="busy");
            Ticket.EnsureRoot();
            using(var gate=File.Open(Path.Combine(Ticket.Root,"send.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                string request;
                var t=Ticket.Create(o.Value,db,o.Url,out request,o.Format);
                t.Save(true);
                if(o.Command=="prepare") return Print(new {id=t.Id,state="prepared",request=request,submitted=false,format=o.Format});
                var client=ready.UI.ViaSession?null:new Client(ready.Pid);
                currentId=t.Id;
                submitted=null;
                Mark("prepared");
                try {
                    if(client==null)Session.Enter(request);
                    else client.Enter(request);
                    Mark("entered");
                } catch(NotSentException ex) {
                    submitted=false;
                    currentId=null;
                    return Fail(ex.Message,"not_sent");
                } catch(Exception) {
                    if(!ConfirmReceipt(t,()=>db.Read(t),Math.Min(3000,o.Timeout*1000)))throw;
                    Mark("reconciled");
                }
                return Poll(o,t,()=>db.Read(t),client);
            }
        }
    }
    [MTAThread]
    public static int Main(string[] args) {
        clock.Restart();
        Console.OutputEncoding=new UTF8Encoding(false);
        try {
            TextReader input=Console.IsInputRedirected ? new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false,true),false) : null;
            options=Options.Parse(args,input);
            return Run(options);
        } catch(Exception ex) {
            return Fail(ex.Message,options==null?"usage":"local_error");
        }
    }
}
