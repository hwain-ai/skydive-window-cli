using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class Options {
    internal const int TaskLimit=800;
    internal string Command, Value, Target, PlanMode, Format="text";
    internal bool Url, Compact, Timing, DryRun, Launch, Check, CaptureOnly;
    internal int Timeout;
    internal bool Dispatch { get {return Command=="run" || Command=="send" || Command=="frame";} }
    internal bool Task { get {return Dispatch || Command=="prepare";} }

    static void Require(bool condition,string message) {
        if(!condition) throw new ArgumentException(message);
    }
    internal static string ReadInput(TextReader input) {
        var buffer=new char[8193];
        int size=input.ReadBlock(buffer,0,buffer.Length);
        Require(size<buffer.Length,Messages.Pick("입력이 너무 깁니다. 한 번에 한 작업만 전달하세요.","Input is too long. Send one task at a time."));
        return Regex.Replace(new string(buffer,0,size).Trim(),@"[\r\n\t\u2028\u2029]+"," ");
    }
    internal static Options Parse(string[] args,TextReader input) {
        var o=new Options { Command=args.Length==0?"help":args[0] };
        if(o.Command=="--check"){o.Command="status";o.Check=true;}
        if(o.Command=="--setup"){o.Command="open";}
        if(o.Command=="--help" || o.Command=="-h")o.Command="help";
        if(o.Command=="session") {
            Require(args.Length==2 && new[]{"start","status","stop","host"}.Contains(args[1]),"skydive session start | status | stop");
            o.Value=args[1];
            return o;
        }
        bool lookup=o.Command=="wait" || o.Command=="result";
        Require(o.Task || lookup || new[]{"status","open","help","--version"}.Contains(o.Command),Messages.Pick("지원하지 않는 명령입니다. skydive --help를 확인하세요.","Unsupported command. See skydive --help."));
        var seen=new HashSet<string>();
        var words=new List<string>();
        bool literal=false,stdin=false;
        string payload=null,plan=null;
        for(int i=1;i<args.Length;i++) {
            string a=args[i];
            if(!literal && a=="--"){literal=true;continue;}
            if(literal || !a.StartsWith("--",StringComparison.Ordinal)){ words.Add(a);continue; }
            Require(seen.Add(a),Messages.Pick("같은 옵션을 두 번 쓸 수 없습니다.","Each option may be used only once."));
            switch(a) {
                case "--json": break; // Every command already returns JSON.
                case "--compact":o.Compact=true;break;
                case "--capture-only":o.CaptureOnly=true;break;
                case "--timing":o.Timing=true;break;
                case "--dry-run":o.DryRun=true;break;
                case "--launch":o.Launch=true;break;
                case "--stdin":stdin=true;break;
                case "--file":case "--plan":
                    Require(++i<args.Length && !String.IsNullOrWhiteSpace(args[i]) && !args[i].StartsWith("--",StringComparison.Ordinal),
                        Messages.Pick("옵션 뒤에 로컬 파일 경로를 지정하세요.","Provide a local file path after the option."));
                    if(a=="--plan")plan=args[i];else payload=args[i];
                    break;
                case "--url":o.Url=true;break;
                case "--format":
                    Require(++i<args.Length && new[]{"text","lines","json"}.Contains(args[i]),Messages.Pick("--format text, lines, json 중 하나를 선택하세요.","Choose --format text, lines, or json."));
                    o.Format=args[i];break;
                case "--timeout":
                    Require(++i<args.Length && Int32.TryParse(args[i],out o.Timeout) && o.Timeout>=1 && o.Timeout<=3600,Messages.Pick("--timeout은 1~3600초입니다.","--timeout must be between 1 and 3600 seconds."));
                    break;
                default: throw new ArgumentException(Messages.Pick("알 수 없는 옵션입니다. skydive --help를 확인하세요.","Unknown option. See skydive --help."));
            }
        }
        Require(o.Task || !(o.Url || seen.Contains("--format") || stdin || o.DryRun || payload!=null || plan!=null),Messages.Pick("작업 명령에만 사용할 수 있는 옵션입니다.","This option requires a task command."));
        Require(plan==null || payload==null,Messages.Pick("복사할 원문은 --file, 실행할 절차는 --plan 중 하나만 지정하세요.","Choose either --file for copied text or --plan for a procedure."));
        if(o.CaptureOnly) {
            Require(o.Command=="frame" && words.Count==1 && WindowFrame.ValidTarget(words[0]) && words[0]!="screen" &&
                !o.Launch && o.Timeout==0 && !stdin && !o.Url && !seen.Contains("--format") && plan==null && payload==null,
                Messages.Pick("frame --capture-only에는 창 하나만 지정하세요. 작업 지시나 전체 화면은 사용할 수 없습니다.",
                    "For frame --capture-only specify one window without a task or full-screen target."));
            o.Target=words[0];
            return o;
        }
        Require(!o.Launch || o.Dispatch && !o.DryRun,Messages.Pick("--launch는 실제 run, send, frame에만 사용합니다.","--launch requires a live run, send, or frame command."));
        Require(o.Timeout==0 || (o.Dispatch || o.Command=="wait") && !o.DryRun,Messages.Pick("--timeout은 run, send, wait, frame에만 사용합니다.","Use --timeout only with run, send, wait, or frame."));
        if(o.Timeout==0)o.Timeout=o.Command=="send"?8:90;
        Require(!o.Url || o.Format=="text",Messages.Pick("--url에 json 또는 lines 형식을 함께 쓸 수 없습니다.","--url cannot be combined with json or lines."));
        if(o.Command=="frame") {
            Require(words.Count>0 && WindowFrame.ValidTarget(words[0]),Messages.Pick("frame 대상은 프로세스명, hwnd:숫자 또는 screen입니다.","The frame target must be a process name, hwnd:NUMBER, or screen."));
            o.Target=words[0];words.RemoveAt(0);
        }
        if(!o.Task) {
            if(lookup) {
                Require(words.Count==1 && Ticket.ValidId(words[0]),Messages.Pick("올바른 작업 ID가 필요합니다.","A valid task ID is required."));
                o.Value=words[0];
            } else Require(words.Count==0,Messages.Pick("이 명령에는 추가 인자가 필요하지 않습니다.","This command takes no extra arguments."));
            return o;
        }
        if(!literal && words.Count==1 && words[0]=="-" && input!=null && !stdin){stdin=true;words.Clear();}
        Require(words.Count==(stdin?0:1),Messages.Pick("따옴표로 묶은 작업 한 개나 --stdin을 사용하세요.","Pass one quoted task or use --stdin."));
        Require(!stdin || input!=null,Messages.Pick("--stdin에는 UTF-8 파이프 입력이 필요합니다.","Pipe UTF-8 input to --stdin."));
        o.Value=stdin?ReadInput(input):words[0];
        Require(!String.IsNullOrWhiteSpace(o.Value) && o.Value.Length<=TaskLimit && o.Value.Trim()==o.Value &&
            !o.Value.Any(Char.IsControl) && !o.Value.Contains('\u2028') && !o.Value.Contains('\u2029'),
            Messages.Pick("작업은 앞뒤 공백 없이 한 줄, 최대 UTF-16 800단위입니다. 여러 줄은 --stdin을 사용하세요.","Use one line of up to 800 UTF-16 units with no leading or trailing whitespace. For multiple lines, use --stdin."));
        if(payload!=null)o.Value=PayloadFile.Bind(payload,o.Value);
        if(plan!=null)o.Value=PayloadFile.Plan(plan,o.Value,out o.PlanMode);
        Require(o.Value.Length<=TaskLimit,Messages.Pick("파일 경로와 안내를 포함해 800단위를 넘었습니다. 경로나 작업 지시를 줄이세요.",
            "The path, guidance and task exceed 800 UTF-16 units. Shorten the path or task."));
        new UTF8Encoding(false,true).GetByteCount(o.Value);
        return o;
    }
}
