using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class ReplyFormatTests {
    static void Check(bool condition,string message) {
        if (!condition) throw new Exception("ReplyFormat: "+message);
    }
    static void Reject(string format,string raw) {
        string answer; object data;
        Check(!ReplyFormat.TryParse(format,raw,out answer,out data) && answer==null && data==null,
            "expected rejection of "+format+" "+raw);
    }
    internal static void Run() {
        string answer; object data;
        foreach (var mode in new[]{null,"text"}) {
            const string raw="  안녕 🙂\n  ";
            Check(ReplyFormat.Instruction(mode)=="" && ReplyFormat.TryParse(mode,raw,out answer,out data)
                && answer==raw && data==null,"plain text unchanged");
        }
        foreach (var mode in new[]{"json","lines"}) {
            var instruction=ReplyFormat.Instruction(mode);
            Check(instruction.Length>0 && instruction.IndexOfAny(new[]{'\r','\n'})<0,"one-line "+mode);
        }
        Reject("html","{}");
        Reject("json",null);
        const string json=@"{""id"":""007"",""a"":[-1.25e2,null,true,false,{},[]],""A"":""\/Date(0)\/""}";
        Check(ReplyFormat.TryParse("json",json,out answer,out data) && answer==json,"nested data");
        var obj=(Dictionary<string,object>)data;
        var values=(object[])obj["a"];
        Check((string)obj["id"]=="007" && (string)obj["A"]=="/Date(0)/" && (decimal)values[0]==-125M
            && values[1]==null && (bool)values[2] && !(bool)values[3],"preserve types and IDs");
        Check(ReplyFormat.TryParse("json"," [ \n1e-28,12345678901234567890123456789,0,-0,2.50e+2 ] ",out answer,out data),
            "representable numbers");
        string encoded=new JavaScriptSerializer().Serialize(data);
        Check(encoded.Contains("12345678901234567890123456789") && encoded.Contains("0.0000000000000000000000000001"),
            "no numeric precision loss on serialization");
        Check(ReplyFormat.TryParse("lines",@"[""한글"","""",""\uD83d\uDE42"",""""]",out answer,out data)
            && answer=="한글\n\n🙂\n" && ((string[])data).Length==4,"blank lines and surrogate pairs");
        Check(ReplyFormat.TryParse("lines","[]",out answer,out data) && answer==""
            && ((string[])data).Length==0,"empty lines");
        Check(ReplyFormat.TryParse("lines",@"[""\""\\\/\b\f\n\r\t""]",out answer,out data)
            && answer=="\"\\/\b\f\n\r\t","escapes");
        foreach (var raw in new[]{"{}","[1]","[null]","[[]]","[\"ok\",false]"}) Reject("lines",raw);
        foreach (var raw in new[]{
            "","1","true","false","null","\"text\"","{","[","[t","{}x","{}{}","[] \u00a0",
            "{foo:1}","{'a':1}","{\"a\":1,}","[1,]","[,1]","[1 2]","[+1]","[01]","[-01]","[1.]",
            "[1e]","[NaN]","[Infinity]","[1e9999]","[1e-29]","[1.00000000000000000000000000001]",
            "[79228162514264337593543950336]","[\"\\x41\"]","[\"\\u123\"]","[\"\\uD800\"]","[\"\\uDC00\"]",
            "[\"a\nb\"]","[{\"x\":false,\"\\u0078\":true}]","{\"__type\":\"T\"}",
            new String('[',33)+new String(']',33), "["+new String(' ',65535)+"]"
        }) Reject("json",raw);
    }
}
