using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed class Ticket {
    public string Id {get;set;}
    public string Profile {get;set;}
    public string RequestHash {get;set;}
    public string Tag {get;set;}
    public long Before {get;set;}
    public long Row {get;set;}
    public string Submission {get;set;}
    public bool Url {get;set;}
    public string Format {get;set;}
#if LOCAL_TESTS
    internal static readonly string Root=Path.Combine(Path.GetTempPath(),"Skydive-local-test-"+Guid.NewGuid().ToString("N"));
#else
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SkydiveAXCLI","tickets-v1");
#endif
    internal static void EnsureRoot() {
        if(!Path.IsPathRooted(Root))throw new IOException(Messages.Pick("사용자 경로를 확인할 수 없습니다.","Could not determine the user directory."));
        foreach(var dir in new[]{Path.GetDirectoryName(Root),Root}) {
            Directory.CreateDirectory(dir);
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException(Messages.Pick("연결된 저장 폴더를 사용할 수 없습니다.","Cannot use a linked storage directory."));
        }
    }
    internal static string Hash(string text) {
        using(var h=SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(new UTF8Encoding(false,true).GetBytes(text)));
    }
    internal static string FileName(string id) {
        if(!ValidId(id)) throw new InvalidDataException(Messages.Pick("유효하지 않은 작업 ID입니다.","Invalid task ID."));
        return Path.Combine(Root,id+".bin");
    }
    internal static bool ValidId(string id) { return id!=null && Regex.IsMatch(id,@"\AZK[0-9]{6}\z"); }
    internal static string Request(string task,bool url,string format,string tag) {
        var extra=ReplyFormat.Instruction(format);
        return task+(extra.Length==0?"":" "+extra)+" Finish by setting the task title to exactly 'OK "+(url?"<original URL>":"<answer>")+" "+tag+
            "'. Replace the angle-bracket placeholder with the exact single-line answer. On failure set title 'NO <reason> "+tag+
            "'. Use the task title only. Do not draw, speak, type or paste the reply into any app.";
    }
    internal static Ticket Create(string task,TaskStore store,bool url,out string request,string format="text") {
        var random=new Random();
        string id;
        do { id="ZK"+random.Next(100000,1000000); } while(File.Exists(FileName(id)));
        string tag=Guid.NewGuid().ToString("N").Substring(0,16).ToUpperInvariant();
        request=Request(task,url,format,tag);
        return new Ticket { Id=id, Before=store.HighWater(), Profile=store.Profile, Tag=tag, RequestHash=Hash(request), Url=url, Format=format };
    }
    internal void Save(bool first) {
        var path=FileName(Id);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var json=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
        var data=ProtectedData.Protect(json,null,DataProtectionScope.CurrentUser);
        try {
            using(var fd=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) fd.Write(data,0,data.Length);
            if(first) File.Move(temp,path); else File.Replace(temp,path,null);
        } finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    internal static Ticket Load(string id) {
        string path=FileName(id);
        if(!File.Exists(path)) throw new IOException(Messages.Pick("해당 작업 번호의 로컬 기록이 없습니다.","No local receipt exists for this task ID."));
        var fi=new FileInfo(path);
        if((fi.Attributes&FileAttributes.ReparsePoint)!=0 || fi.Length>16384) throw new IOException(Messages.Pick("유효하지 않은 로컬 기록입니다.","Invalid local receipt."));
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        var t=new JavaScriptSerializer().Deserialize<Ticket>(Encoding.UTF8.GetString(bytes));
        if(t==null || t.Id!=id || t.Before<0 || t.Tag==null || !Regex.IsMatch(t.Tag,@"\A[A-F0-9]{16}\z") ||
            String.IsNullOrEmpty(t.RequestHash) || String.IsNullOrEmpty(t.Profile)) throw new IOException(Messages.Pick("로컬 기록이 요청과 일치하지 않습니다.","The local receipt does not match the request."));
        return t;
    }
    internal TaskRow Match(IEnumerable<TaskRow> rows) {
        var matches=rows.Where(r=>r.id>Before && r.request!=null && Hash(r.request)==RequestHash).ToArray();
        if(matches.Length>1) throw new InvalidDataException(Messages.Pick("같은 작업이 여러 건이어서 결과를 선택하지 않았습니다.","Multiple tasks matched. No result was selected."));
        if(matches.Length==0) {
            if(Row>0) throw new InvalidDataException(Messages.Pick("연결된 작업이 사라졌거나 변경됐습니다.","The associated task was removed or changed."));
            return null;
        }
        var current=matches[0];
        Guid g;
        if(current.source!="typed" || !Guid.TryParseExact(current.submission_id,"D",out g) || g==Guid.Empty)
            throw new InvalidDataException(Messages.Pick("유효하지 않은 작업 출처 또는 제출 번호입니다.","Invalid task source or submission ID."));
        if(Row!=0 && (Row!=current.id || Submission!=current.submission_id))
            throw new InvalidDataException(Messages.Pick("제출 번호가 바뀌어 답변을 반환하지 않았습니다.","The submission ID changed. No reply was returned."));
        return current;
    }
    internal string Decode(TaskRow row,out string text) {
        text=null;
        if(row==null) return "unconfirmed";
        if(row.state!="done") return new[]{"failed","cancelled","canceled","stopped","error","interrupted"}.Contains(row.state) ? "failed" : "pending";
        if(new[]{"failed","cancelled","canceled","stopped","error","interrupted"}.Contains(row.reason)) return "failed";
        string title=row.title??"";
        string end=" "+Tag;
        if(!title.EndsWith(end,StringComparison.Ordinal) || title.Length<=3+end.Length || title.Length>65536 ||
            title.Any(Char.IsControl) || title.Contains('\u2028') || title.Contains('\u2029')) return "unverified";
        bool ok=title.StartsWith("OK ",StringComparison.Ordinal);
        if(!ok && !title.StartsWith("NO ",StringComparison.Ordinal)) return "unverified";
        string raw=title.Substring(3,title.Length-3-end.Length);
        if(String.IsNullOrWhiteSpace(raw) || raw.Trim()!=raw || raw.Contains(Tag) ||
            raw=="<answer>" || raw=="<original URL>" || raw=="<reason>") return "unverified";
        if(ok && Url) {
            Uri parsed;
            if(raw.Any(Char.IsWhiteSpace) || raw.Contains("\\") || Regex.IsMatch(raw,@"%(?![a-fA-F0-9]{2})") || !Uri.TryCreate(raw,UriKind.Absolute,out parsed) ||
               (parsed.Scheme!="https" && parsed.Scheme!="http") || String.IsNullOrEmpty(parsed.Host)) return "unverified";
        }
        text=raw;
        return ok?"result":"failed";
    }
}
