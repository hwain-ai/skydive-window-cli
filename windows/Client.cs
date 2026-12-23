using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using UIA;

// Only known refusals before SetValue can be reported as definitively unsent.
internal sealed class NotSentException : InvalidOperationException {
    internal NotSentException(string message) : base(message) {}
}

internal sealed class Snapshot {
    internal string State="unknown";
    internal bool ViaSession, SessionReady;
    internal bool Stopped, Working, Setup, Ambiguous, HasEditor, ReadOnly, Incomplete, Blocked, VoiceError;
    internal string EditorText="absent", SavedLabel="absent";
    internal bool HasDraft {get {return EditorText=="text" || SavedLabel=="text";}}
    internal bool CollapsedDraft {get {return State=="idle" && SavedLabel=="text" && !HasEditor && OpenButton!=null;}}
    internal IntPtr Root;
    internal IUIAutomationElement Field, OpenButton;
    internal IUIAutomationValuePattern Value;

    internal void Classify() {
        State = Setup ? "setup_required" : Working ? "working" : Stopped ? "active" : Blocked ? "access_denied" :
            Incomplete || Ambiguous ? "unknown" : HasEditor || OpenButton!=null ? "idle" : "unknown";
    }
    internal bool Ready {
        get { return State=="idle" && !HasDraft && !ReadOnly && (SessionReady || Value!=null || (!HasEditor && OpenButton!=null)); }
    }
}

internal sealed class Client {
    readonly IUIAutomation api=new CUIAutomation8();
    readonly int pid;
    public Client(int id) {
        pid=id;
        var v2=api as IUIAutomation2;
        if (v2!=null) { v2.ConnectionTimeout=1200; v2.TransactionTimeout=1600; }
    }
    internal static bool IsSetup(string title) {
        return String.Equals(title,"Set Up Skydive",StringComparison.OrdinalIgnoreCase) ||
            title=="设置 Skydive" || title=="設定 Skydive" || title=="Skydive 설정" || title=="스카이다이브 설정";
    }
    static bool IsVisible(IUIAutomationElement e) {
        if (e.CurrentIsOffscreen!=0) return false;
        var rect=e.CurrentBoundingRectangle;
        return rect.right>rect.left && rect.bottom>rect.top;
    }
    internal static bool Editor(int type,string id,string name) {
        return type==50004 && (id=="TaskText" || name=="Control computer" || name=="控制电脑" || name=="控制计算机" || name=="컴퓨터 제어");
    }
    internal static string TextKind(string value) {
        if(value==null)return "unknown";
        if(value.Length==0)return "empty";
        return value.All(c=>Char.IsWhiteSpace(c) || c=='\u200b' || c=='\ufeff') ? "blank" : "text";
    }
    internal static bool Empty(string value) {
        string kind=TextKind(value);
        return kind=="empty" || kind=="blank";
    }
    internal static bool VoiceMessage(string name) {
        return name=="Couldn’t start voice" || name=="Couldn't start voice" || name=="음성을 시작할 수 없습니다";
    }
    void Inspect(IUIAutomationElement e,IntPtr root,Snapshot s) {
        if(e.CurrentProcessId!=pid || !IsVisible(e)) return;
        string id=e.CurrentAutomationId, name=e.CurrentName??"";
        int type=e.CurrentControlType;
        bool voice=type!=50004 && VoiceMessage(name) && Native.Title(root)=="Skydive task";
        if(voice)s.VoiceError=true;
        if(id=="SavedDraft" && s.SavedLabel!="text") s.SavedLabel=voice?"voice_error":TextKind(name);
        if(id=="StopHint" || id=="StopAction" || (type==50000 &&
            (id=="Stop" || name=="Stop Skydive" || name=="停止 Skydive" || name=="Skydive 중지"))) s.Stopped=true;
        if(name=="Working" || name=="正在工作" || name=="工作中" || name=="작업 중") s.Working=true;
        if(type==50000 && (id=="Rest" || name=="Control computer" || name=="控制电脑" || name=="컴퓨터 제어") && e.CurrentIsEnabled!=0)
            s.OpenButton=e;
        if(!Editor(type,id,name) || e.CurrentIsPassword!=0) return;
        if (s.Field!=null && api.CompareElements(s.Field,e)==0) { s.Ambiguous=true; return; }
        s.HasEditor=true; s.Field=e; s.Root=root;
        s.Value=e.GetCurrentPattern(10002) as IUIAutomationValuePattern;
        s.ReadOnly=e.CurrentIsEnabled==0 || s.Value==null || s.Value.CurrentIsReadOnly!=0;
        string kind=TextKind(s.Value==null?null:s.Value.CurrentValue);
        if(kind=="unknown")s.ReadOnly=true;
        if(s.EditorText!="text")s.EditorText=kind;
    }
    internal IEnumerable<IUIAutomationElement> Nodes(IntPtr root) {
        if(Native.Pid(root)!=pid) yield break;
        var start=api.ElementFromHandle(root);
        if(start==null || start.CurrentProcessId!=pid) yield break;
        yield return start;
        var children=start.FindAll(TreeScope.TreeScope_Descendants,api.CreateTrueCondition());
        int count=children.Length;
        if(count>4096) throw new InvalidOperationException(Messages.Pick("Skydive 창의 전체 상태를 확인할 수 없습니다.","Could not verify the complete Skydive window state."));
        for(int i=0;i<count;++i) {
            var e=children.GetElement(i);
            if(e.CurrentProcessId==pid) yield return e;
        }
    }
    internal Snapshot Read() {
        var s=new Snapshot();
        if(pid==0 || !Native.IsOfficial(pid)) { s.State="closed"; return s; }
        var wins=Native.Windows(pid);
        foreach (var h in wins) if(IsSetup(Native.Title(h))) {s.Setup=true; s.Classify(); return s;}
        foreach(var h in wins) {
            string cls=Native.Class(h);
            if (cls=="tooltips_class32" || cls=="#32768" || cls=="IME" ||
                cls.StartsWith("OpenAI.Skydive.Taskbar.",StringComparison.Ordinal)) continue;

            if(cls=="OpenAI.Skydive.Overlay") continue;
            try {
                var nodes=Nodes(h).ToList();
                foreach(var e in nodes) Inspect(e,h,s);
                if(nodes.Count==1 && cls=="WinUIDesktopWin32WindowClass" && Native.Title(h)=="Skydive" &&
                    !new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(
                         System.Security.Principal.WindowsBuiltInRole.Administrator)) s.Blocked=true;
                Native.Rect r;
                if (!s.HasEditor && s.OpenButton==null && Native.GetWindowRect(h,out r) &&
                    r.Right-r.Left>50 && r.Bottom-r.Top>15 && r.Bottom-r.Top<650) {
                    var pt=new tagPOINT {x=(r.Left+r.Right)/2,y=(r.Top+r.Bottom)/2};
                    var hit=api.ElementFromPoint(pt);
                    if (hit!=null && hit.CurrentProcessId==pid) Inspect(hit,h,s);
                }
            } catch (UnauthorizedAccessException) { s.Blocked=true; }
            catch (COMException) { s.Incomplete=true; }
        }
        s.Classify();
        return s;
    }
    bool Focused(Snapshot s) {
        var focus=api.GetFocusedElement();
        return focus!=null && focus.CurrentProcessId==pid && s.Field!=null &&
            s.Field.CurrentHasKeyboardFocus!=0 && api.CompareElements(s.Field,focus)!=0;
    }
    // UI Automation can expose the edit control before it is ready. Only observe while waiting.
    Snapshot WaitForEditor(bool requireFocus) {
        var timer=System.Diagnostics.Stopwatch.StartNew();
        Snapshot current;
        do {
            Thread.Sleep(90);
            current=Read();
            if(current.HasDraft || current.Blocked || current.Setup || current.Stopped || current.Working ||
               current.Ambiguous || current.State=="closed")break;
            if(current.Ready && current.Field!=null && current.Value!=null &&
               Empty(current.Value.CurrentValue) && (!requireFocus || Focused(current))) break;
        } while(timer.ElapsedMilliseconds<(requireFocus?1000:3000));
        return current;
    }
    void OpenText(Snapshot s) {
        var open=s.OpenButton.GetCurrentPattern(10000) as IUIAutomationInvokePattern;
        if(open==null) throw new InvalidOperationException(Messages.Pick("컴퓨터 제어 입력창을 열어야 합니다. 전송하지 않았습니다.","Open the Control computer field. Nothing was sent."));
        open.Invoke();
    }
    // Explicit open only. A collapsed draft label is not permission to write.
    internal void RevealDraft() {
        var s=Read();
        if(!s.CollapsedDraft)return;
        OpenText(s);
        Thread.Sleep(400);
    }
    Snapshot PrepareEditor() {
        var s=Read();
        if(s.Blocked) throw new InvalidOperationException(Messages.Pick("Windows가 입력창 접근을 거부해 전송하지 않았습니다.","Windows denied access to the input field. Nothing was sent."));
        if(s.Setup) throw new InvalidOperationException(Messages.Pick("Skydive 초기 설정이 필요해 전송하지 않았습니다.","Skydive setup is required. Nothing was sent."));
        if(s.State=="closed") throw new InvalidOperationException(Messages.Pick("Skydive가 닫혀 있어 전송하지 않았습니다.","Skydive is closed. Nothing was sent."));
        if(s.HasDraft) throw new InvalidOperationException(Messages.Pick("기존 초안을 유지하고 전송하지 않았습니다.","Your draft was preserved. Nothing was sent."));
        if(!s.Ready) throw new InvalidOperationException(Messages.Pick("작업 중이거나 입력창이 없어 전송하지 않았습니다. 상태를 확인하세요.","Skydive is busy or the input field is unavailable. Nothing was sent. Check the status."));
        if(s.Field==null) {
            OpenText(s);
            s=WaitForEditor(false);
        }
        if(!s.Ready || s.Field==null || s.Value==null || !Empty(s.Value.CurrentValue))
            throw new InvalidOperationException(Messages.Pick("빈 입력창이 없어 전송하지 않았습니다.","No empty input field was found. Nothing was sent."));
        s.Field.SetFocus();
        s=WaitForEditor(true);
        if(!s.Ready || !Focused(s) || s.Value==null || !Empty(s.Value.CurrentValue))
            throw new InvalidOperationException(Messages.Pick("입력 위치를 확인할 수 없어 전송하지 않았습니다.","Could not verify input focus. Nothing was sent."));
        return s;
    }
    internal void Enter(string text) {
        Snapshot s;
        try { s=PrepareEditor(); }
        catch(InvalidOperationException ex){throw new NotSentException(ex.Message);}
        s.Value.SetValue(text);
        Thread.Sleep(200);
        s=Read();
        if(s.State!="idle" || !Focused(s) || s.Value==null || s.Value.CurrentValue!=text || !Native.Submit(pid,s.Root))
            throw new InvalidOperationException(Messages.Pick("초안 또는 입력 위치를 확인하지 못했습니다. 다시 보내기 전에 Skydive 입력창을 확인하세요.","Could not verify the draft or input focus. Check the Skydive input field before resending."));
    }
}
