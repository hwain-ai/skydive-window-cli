using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Validate at both the CLI and privileged boundary. No host shell or file operation on this wire.
internal sealed class VmCommand {
    internal string Action, Wire, Text;
    internal int[] Keys;
    internal int X,Y;
    internal bool IsInput {get {return Action=="key" || Action=="type" || Action=="move" || Action=="click";}}

    static readonly Dictionary<string,int> KeyNames=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) {
        {"win",91},{"alt",18},{"ctrl",17},{"shift",16},
        {"backspace",8},{"tab",9},{"enter",13},{"esc",27},{"space",32},{"pageup",33},{"pagedown",34},
        {"end",35},{"home",36},{"left",37},{"up",38},{"right",39},{"down",40},{"insert",45},{"delete",46}
    };
    internal static bool ValidName(string name) {
        return name!=null && Regex.IsMatch(name,@"\A[\p{L}\p{Nd}_][\p{L}\p{Nd}_. -]{0,63}\z") && name==name.TrimEnd(' ','.');
    }
    static void Require(bool ok) {
        if(!ok)throw new ArgumentException(Messages.Pick("지원하지 않는 VM 명령 또는 인자입니다. skyvm --help를 확인하세요.",
            "Unsupported VM command or argument. Run skyvm --help."));
    }
    static int[] ParseKeys(string value) {
        string[] parts=value.Split('+');
        Require(parts.Length<=5);
        var keys=new List<int>();
        foreach(string part in parts) {
            int key;
            if(!KeyNames.TryGetValue(part,out key)) {
                if(Regex.IsMatch(part,@"\A[A-Za-z0-9]\z"))key=(int)Char.ToUpperInvariant(part[0]);
                else {
                    Require(Regex.IsMatch(part,@"\A[fF](?:[1-9]|1[0-2])\z"));
                    key=111+Int32.Parse(part.Substring(1),CultureInfo.InvariantCulture);
                }
            }
            bool modifier=key==16 || key==17 || key==18 || key==91;
            Require(!keys.Contains(key) && (keys.Count==parts.Length-1 ? (!modifier || (key==91 && parts.Length==1)) : modifier));
            keys.Add(key);
        }
        Require(!(keys.Contains(17) && keys.Contains(18) && keys.Contains(46)));
        return keys.ToArray();
    }
    static int Coordinate(string text,int limit) {
        int n;
        Require(Int32.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out n) && n>=0 && n<limit);
        return n;
    }
    internal static VmCommand Parse(params string[] words) {
        Require(words.Length>0 && words.All(w=>!String.IsNullOrEmpty(w) && !w.Any(Char.IsControl)));
        var cmd=new VmCommand {Action=words[0],Wire=String.Join("\t",words)};
        switch(cmd.Action) {
            case "status": case "stop": case "frame":
                Require(words.Length==1);break;
            case "key":
                Require(words.Length==2);cmd.Keys=ParseKeys(words[1]);break;
            case "type":
                Require(words.Length==2 && words[1].Length<=100 && words[1].IndexOfAny(new[]{'\u2028','\u2029'})<0);
                new UTF8Encoding(false,true).GetByteCount(words[1]);
                cmd.Text=words[1];break;
            case "click": case "move":
                Require(words.Length==3);cmd.X=Coordinate(words[1],1024);cmd.Y=Coordinate(words[2],768);break;
            default:Require(false);break;
        }
        return cmd;
    }
}
