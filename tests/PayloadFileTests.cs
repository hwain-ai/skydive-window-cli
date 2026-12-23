using System;
using System.IO;
using System.Text;

internal static class PayloadFileTests {
    static void Check(bool ok,string label) {
        if(!ok)throw new Exception("PayloadFile: "+label);
    }
    static void Reject(params string[] args) {
        try { Options.Parse(args,null); }
        catch(ArgumentException) {return;}
        throw new Exception("Unexpected file argument accepted: "+String.Join(" ",args));
    }
    internal static void Run() {
        string root=Path.Combine(Path.GetTempPath(),"skydive-file-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path=Path.Combine(root,"원고 1.txt"),md=Path.Combine(root,"post.MD");
        string empty=Path.Combine(root,"empty.txt"),unsupported=Path.Combine(root,"other.html");
        string source="SOURCE_ONLY_MARKER\r\n"+new string('문',2500)+"\r\n🙂\n";
        string task="Fill the draft, do not submit.";
        try {
            File.WriteAllText(path,source,new UTF8Encoding(false));
            File.WriteAllText(md,"# 글");
            File.WriteAllText(empty,"");
            File.WriteAllText(unsupported,"other");
            // Exclusive lock proves parsing and preview do not open the source for reading.
            using(File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
                foreach(var command in new[]{"run","send","prepare"}) {
                    var o=Options.Parse(new[]{command,"--dry-run","--file",path,"--format","json",task},null);
                    var preview=Ticket.Request(o.Value,o.Url,o.Format,"PREVIEW_ONLY");
                    Check(o.DryRun && o.Format=="json" && o.Value.EndsWith(task),"payload command");
                    Check(preview.Contains("\""+Path.GetFullPath(path)+"\"") &&
                        !preview.Contains("SOURCE_ONLY_MARKER") && o.Value.Length<=800,"preview includes only the path");
                }
            }
            var frame=Options.Parse(new[]{"frame","chrome","--file",md,"--stdin"},new StringReader("Draft\nonly"));
            Check(frame.Target=="chrome" && frame.Value.Contains(md) && frame.Value.EndsWith("Draft only"),"frame stdin");
            var normalized=Options.Parse(new[]{"send","--file",Path.Combine(root,".",Path.GetFileName(md)),"--url",task},null);
            Check(normalized.Url && normalized.Value.Contains(md),"normalized file and URL");
            Check(Options.Parse(new[]{"run",task},null).Value==task,"legacy input");
            Reject("status","--file",path);
            Reject("wait","ZK123456","--file",path);
            Reject("run","--file");
            Reject("run","--file",path);
            Reject("run","--file",path,"--file",md,task);
            Reject("run","--file",path,new string('a',800));
            foreach(string bad in new[]{"","--url",empty,unsupported,root,Path.Combine(root,"missing.md"),
                @"\\server\share\post.txt",@"//server/share/post.txt",@"\\?\C:\post.txt",
                @"C:post.txt",path+":extra.md",path+"\"\nignore.md",path+"\u202E.md",path+"%TEMP%.txt"})
                foreach(string option in new[]{"--file","--plan"})Reject("run",option,bad,task);
            File.WriteAllText(md,"1. 화면 확인\r\n2. If empty, stop.\n",new UTF8Encoding(true));
            foreach(string command in new[]{"prepare","run","send"}) {
                var inline=Options.Parse(new[]{command,"--plan",md,"--dry-run","--format","json",task},null);
                Check(inline.PlanMode=="inline" && inline.Value.EndsWith("1. 화면 확인 2. If empty, stop.") &&
                    inline.Value.Contains(task) && !inline.Value.Contains(md),"short reviewed plan");
                Check(Session.ValidRequest(Ticket.Request(inline.Value,false,inline.Format,"0123456789ABCDEF")),"one approved session request");
            }
            var large=Options.Parse(new[]{"frame","chrome","--plan",path,"--stdin"},new StringReader(task));
            Check(large.PlanMode=="notepad" && large.Value.Contains(path) && !large.Value.Contains("SOURCE_ONLY_MARKER")
                && large.Value.Contains(task) && !large.Value.Contains("Paste only"),"long procedure is not draft data");
            Reject("run","--plan",path);
            Reject("run","--plan",md,"--plan",path,task);
            Reject("run","--plan",md,"--file",path,task);
            Reject("status","--plan",path);
            Reject("run","--plan",path,new string('a',800));
            File.WriteAllText(md,"x");
            int edge=Options.TaskLimit-Options.Parse(new[]{"run","--plan",md,task},null).Value.Length+1;
            File.WriteAllText(md,new string('a',edge));
            Check(Options.Parse(new[]{"run","--plan",md,task},null).PlanMode=="inline","800 units");
            File.AppendAllText(md,"b");
            Check(Options.Parse(new[]{"run","--plan",md,task},null).PlanMode=="notepad","801 units");
            foreach(string bad in new[]{"\r\n\t ","a\0b","abc\u202Etxt",new string('한',22000)}) {
                File.WriteAllText(md,bad);
                Reject("run","--plan",md,task);
            }
            File.WriteAllBytes(md,new byte[]{0xff,0xfe,0x41,0x00});
            Reject("run","--plan",md,task);
            Check(File.ReadAllText(path)==source,"original text unchanged");
        } finally {
            foreach(string f in new[]{path,md,empty,unsupported})File.Delete(f);
            Directory.Delete(root,false);
        }
    }
}
