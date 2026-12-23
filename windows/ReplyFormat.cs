using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

internal static class ReplyFormat {
    internal static string Instruction(string format) {
        switch (format) {
            case null: case "text": return "";
            case "json": return "Return the answer as one compact JSON object or array, without markdown or duplicate keys. Preserve IDs and long numbers as strings.";
            case "lines": return "Return the answer as a compact JSON array of strings, one item per line in order, without markdown. Use empty strings for blank lines.";
            default: throw new ArgumentException(Messages.Pick("지원하지 않는 응답 형식입니다.","Unsupported reply format."), "format");
        }
    }

    internal static bool TryParse(string format, string raw, out string answer, out object data) {
        answer=null; data=null;
        if (raw==null) return false;
        if (format==null || format=="text") { answer=raw; return true; }
        if ((format!="json" && format!="lines") || raw.Length>65536) return false;
        object parsed;
        try { parsed=new Reader(raw).Read(); }
        catch (FormatException) { return false; }
        var array=parsed as object[];
        if (format=="json") {
            if (array==null && !(parsed is Dictionary<string,object>)) return false;
            answer=raw; data=parsed;
        } else {
            if (array==null || Array.Exists(array, item=>!(item is string))) return false;
            var lines=Array.ConvertAll(array, item=>(string)item);
            answer=String.Join("\n",lines); data=lines;
        }
        return true;
    }

    // JavaScriptSerializer accepts non-JSON syntax and collapses repeated keys.
    // Only produce plain data here. Never let a response name a runtime type.
    sealed class Reader {
        static readonly Regex Number=new Regex(@"\G-?(0|[1-9][0-9]*)(?:\.([0-9]+))?(?:[eE]([+-]?[0-9]+))?");
        readonly string source;
        int pos;
        internal Reader(string value) { source=value; }

        internal object Read() {
            var value=Value(0);
            SkipSpace();
            if (pos!=source.Length) throw new FormatException();
            return value;
        }
        void SkipSpace() {
            while (pos<source.Length && " \t\r\n".IndexOf(source[pos])>=0) pos++;
        }
        bool Take(char c) {
            SkipSpace();
            if (pos==source.Length || source[pos]!=c) return false;
            pos++; return true;
        }
        void Require(char c) { if (!Take(c)) throw new FormatException(); }
        object Literal(string text,object value) {
            if (String.CompareOrdinal(source,pos,text,0,text.Length)!=0) throw new FormatException();
            pos+=text.Length; return value;
        }
        object Value(int depth) {
            SkipSpace();
            if (pos==source.Length) throw new FormatException();
            switch(source[pos]) {
                case '"': return Quoted();
                case 't': return Literal("true",true);
                case 'f': return Literal("false",false);
                case 'n': return Literal("null",null);
                case '{':
                    if (depth>=32) throw new FormatException();
                    pos++;
                    var obj=new Dictionary<string,object>(StringComparer.Ordinal);
                    if (!Take('}')) {
                        do {
                            var key=Quoted();
                            if (key=="__type" || obj.ContainsKey(key)) throw new FormatException();
                            Require(':');
                            obj.Add(key,Value(depth+1));
                        } while (Take(','));
                        Require('}');
                    }
                    return obj;
                case '[':
                    if (depth>=32) throw new FormatException();
                    pos++;
                    var items=new List<object>();
                    if (!Take(']')) {
                        do { items.Add(Value(depth+1)); } while (Take(','));
                        Require(']');
                    }
                    return items.ToArray();
                default: return Numeric();
            }
        }
        decimal Numeric() {
            var token=Number.Match(source,pos);
            if (!token.Success) throw new FormatException();
            pos+=token.Length;
            // Decimal.TryParse can silently round, including underflow to zero.
            // Check coefficient and scale separately before converting.
            var fraction=token.Groups[2].Value;
            var digits=(token.Groups[1].Value+fraction).TrimStart('0');
            if (digits.Length==0) return 0M;
            var coefficient=digits.TrimEnd('0');
            int exponent=0;
            if (token.Groups[3].Success && !Int32.TryParse(token.Groups[3].Value,
                NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out exponent)) throw new FormatException();
            long scale=(long)fraction.Length-exponent-(digits.Length-coefficient.Length);
            decimal number;
            if (scale>28 || scale< -28 || coefficient.Length>29 ||
                !Decimal.TryParse(coefficient,NumberStyles.None,CultureInfo.InvariantCulture,out number) ||
                !Decimal.TryParse(token.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out number) ||
                number==0M) throw new FormatException();
            return number;
        }
        string Quoted() {
            Require('"');
            var value=new StringBuilder();
            bool high=false;
            while (pos<source.Length) {
                char c=source[pos++];
                if (c=='"' && !high) return value.ToString();
                if (c<' ') throw new FormatException();
                if (c=='\\') {
                    if (pos==source.Length) throw new FormatException();
                    c=source[pos++];
                    if (c=='u') {
                        int code=0;
                        for (int i=0;i<4;i++) {
                            if (pos==source.Length) throw new FormatException();
                            int digit="0123456789abcdefABCDEF".IndexOf(source[pos++]);
                            if (digit<0) throw new FormatException();
                            code=code*16+(digit<16 ? digit : digit-6);
                        }
                        c=(char)code;
                    } else {
                        int index="\"\\/bfnrt".IndexOf(c);
                        if (index<0) throw new FormatException();
                        c="\"\\/\b\f\n\r\t"[index];
                    }
                }
                if (Char.IsLowSurrogate(c)!=high) throw new FormatException();
                high=Char.IsHighSurrogate(c);
                value.Append(c);
            }
            throw new FormatException();
        }
    }
}
