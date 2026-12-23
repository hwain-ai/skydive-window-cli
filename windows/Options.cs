using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class Options {
    internal string Command, Value, Target, Format="text";
    internal bool Url, Compact, Timing, DryRun, Launch, Check;
    internal int Timeout;
    internal bool Dispatch { get {return Command=="run" || Command=="send" || Command=="frame";} }
    internal bool Task { get {return Dispatch || Command=="prepare";} }

    static void Require(bool condition,string message) {
        if(!condition) throw new ArgumentException(message);
    }
    internal static string ReadInput(TextReader input) {
        var buffer=new char[8193];
        int size=input.ReadBlock(buffer,0,buffer.Length);
        Require(size<buffer.Length,"입력이 너무 깁니다. 한 번에 한 작업만 전달하세요.");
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
        Require(o.Task || lookup || new[]{"status","open","help","--version"}.Contains(o.Command),"지원하지 않는 명령입니다. skydive --help를 확인하세요.");
        var seen=new HashSet<string>();
        var words=new List<string>();
        bool literal=false,stdin=false;
        for(int i=1;i<args.Length;i++) {
            string a=args[i];
            if(!literal && a=="--"){literal=true;continue;}
            if(literal || !a.StartsWith("--",StringComparison.Ordinal)){ words.Add(a);continue; }
            Require(seen.Add(a),"같은 옵션을 두 번 쓸 수 없습니다.");
            switch(a) {
                case "--json": break; // Every command already returns JSON.
                case "--compact":o.Compact=true;break;
                case "--timing":o.Timing=true;break;
                case "--dry-run":o.DryRun=true;break;
                case "--launch":o.Launch=true;break;
                case "--stdin":stdin=true;break;
                case "--url":o.Url=true;break;
                case "--format":
                    Require(++i<args.Length && new[]{"text","lines","json"}.Contains(args[i]),"--format text, lines, json 중 하나를 선택하세요.");
                    o.Format=args[i];break;
                case "--timeout":
                    Require(++i<args.Length && Int32.TryParse(args[i],out o.Timeout) && o.Timeout>=1 && o.Timeout<=3600,"--timeout은 1~3600초입니다.");
                    break;
                default: throw new ArgumentException("알 수 없는 옵션입니다. skydive --help를 확인하세요.");
            }
        }
        Require(o.Task || !(o.Url || seen.Contains("--format") || stdin || o.DryRun),"작업 명령에만 사용할 수 있는 옵션입니다.");
        Require(!o.Launch || o.Dispatch && !o.DryRun,"--launch는 실제 run, send, frame에만 사용합니다.");
        Require(o.Timeout==0 || (o.Dispatch || o.Command=="wait") && !o.DryRun,"--timeout은 run, send, wait, frame에만 사용합니다.");
        if(o.Timeout==0)o.Timeout=o.Command=="send"?8:90;
        Require(!o.Url || o.Format=="text","--url에 json 또는 lines 형식을 함께 쓸 수 없습니다.");
        if(o.Command=="frame") {
            Require(words.Count>0 && WindowFrame.ValidTarget(words[0]),"frame 대상은 프로세스명, hwnd:숫자 또는 screen입니다.");
            o.Target=words[0];words.RemoveAt(0);
        }
        if(!o.Task) {
            if(lookup) {
                Require(words.Count==1 && Ticket.ValidId(words[0]),"올바른 작업 ID가 필요합니다.");
                o.Value=words[0];
            } else Require(words.Count==0,"이 명령에는 추가 인자가 필요하지 않습니다.");
            return o;
        }
        if(!literal && words.Count==1 && words[0]=="-" && input!=null && !stdin){stdin=true;words.Clear();}
        Require(words.Count==(stdin?0:1),"따옴표로 묶은 작업 한 개나 --stdin을 사용하세요.");
        Require(!stdin || input!=null,"--stdin에는 UTF-8 파이프 입력이 필요합니다.");
        o.Value=stdin?ReadInput(input):words[0];
        Require(!String.IsNullOrWhiteSpace(o.Value) && o.Value.Length<=800 && o.Value.Trim()==o.Value &&
            !o.Value.Any(Char.IsControl) && !o.Value.Contains('\u2028') && !o.Value.Contains('\u2029'),
            "작업은 앞뒤 공백 없이 한 줄, 최대 UTF-16 800단위입니다. 여러 줄은 --stdin을 사용하세요.");
        new UTF8Encoding(false,true).GetByteCount(o.Value);
        return o;
    }
}
