using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
// Only open the installed application's task store in SQLITE_OPEN_READONLY.
// No permissions, schema, history, or account data are modified.
internal sealed class TaskStore : IDisposable {
    internal const int SupportedSchema=4;
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_db_readonly(IntPtr db,string name);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr stmt,int i);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_blob(IntPtr stmt,int i);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt,int i);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_int64(IntPtr stmt,int i,long value);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text(IntPtr stmt,int i,byte[] value,int size,IntPtr destructor);
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    internal readonly string Profile;
    IntPtr db;
    static bool Regular(string path) { return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0; }
    internal static string Locate() {
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex","skydive","tasks");
        if(!Directory.Exists(root) || !Regular(root)) throw new IOException(Messages.Pick("Skydive 작업 기록이 없습니다. 초기 설정을 확인하세요.","No Skydive task store found. Check the initial setup."));
        var files=Directory.GetDirectories(root,"com.openai.skydive.*").Where(Regular)
            .SelectMany(dir=>Directory.GetDirectories(dir)).Where(Regular)
            .Select(p=>Path.Combine(p,"primary.sqlite3")).Where(File.Exists).Where(Regular).ToList();
        if(files.Count!=1) throw new IOException(String.Format(Messages.Pick("작업 저장소가 하나여야 합니다. 현재 {0}개입니다.","Expected one task store. Found {0}."),files.Count));
        return files[0];
    }
    internal TaskStore(string file) {
        Profile=Ticket.Hash(Path.GetFullPath(file));
        foreach(var suffix in new[]{"","-wal","-shm"}) {
            if(!File.Exists(file+suffix) || !Regular(file+suffix)) throw new IOException(Messages.Pick("작업 기록이 활성화되지 않았습니다. Skydive를 열어 확인하세요.","The task store is inactive. Open Skydive and check again."));
        }
        try {
            Check(sqlite3_open_v2(Utf8.GetBytes(file+"\0"),out db,1,IntPtr.Zero));
            if(sqlite3_db_readonly(db,"main")!=1) throw new IOException(Messages.Pick("작업 기록을 읽기 전용으로 열 수 없습니다.","Could not open the task store in read-only mode."));
            Check(sqlite3_busy_timeout(db,800));
            Execute("PRAGMA query_only=ON");
            Execute("PRAGMA trusted_schema=OFF");
            if(Scalar("PRAGMA user_version")!=SupportedSchema ||
               Scalar("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='tasks'")!=1)
                throw new IOException(String.Format(Messages.Pick("지원하지 않는 작업 저장 형식입니다. 구조 버전 {0}이 필요합니다.","Unsupported task store format. Schema version {0} is required."),SupportedSchema));
            // Refuse unexpected layouts before any dispatch.
            if(Scalar("SELECT count(*) FROM pragma_table_info('tasks') WHERE (name='id' AND type='INTEGER' AND pk=1) OR (name='record' AND type='BLOB')")!=2)
                throw new IOException(Messages.Pick("작업 기록의 필드가 예상과 다릅니다.","Unexpected fields in the task store."));
        } catch { Dispose(); throw; }
    }
    internal long HighWater() { return Scalar("SELECT IFNULL(MAX(id),0) FROM tasks"); }
    static void Check(int rc) { if(rc!=0) throw new IOException(Messages.Pick("작업 기록 읽기 오류 SQLite ","Could not read the task store. SQLite error ")+rc); }
    IntPtr Prepare(string sql) {
        IntPtr s;
        Check(sqlite3_prepare_v2(db,Utf8.GetBytes(sql+"\0"),-1,out s,IntPtr.Zero));
        return s;
    }
    void Execute(string sql) {
        var s=Prepare(sql);
        try { int rc=sqlite3_step(s); if(rc!=101 && rc!=100) Check(rc); }
        finally { sqlite3_finalize(s); }
    }
    long Scalar(string sql) {
        var s=Prepare(sql);
        try {
            int rc=sqlite3_step(s);
            if(rc!=100) Check(rc);
            return sqlite3_column_int64(s,0);
        } finally { sqlite3_finalize(s); }
    }
    internal List<TaskRow> Read(Ticket ticket) {
        if(ticket.Profile!=Profile || Scalar("PRAGMA user_version")!=SupportedSchema || ticket.Before>HighWater()) throw new IOException(Messages.Pick("작업 저장소가 바뀌었거나 이전 상태로 돌아갔습니다.","The task store changed or was rolled back."));
        var list=new List<TaskRow>();
        // Only decode records containing this ticket's random marker.
        var s=Prepare("SELECT id,record FROM tasks WHERE id>?1 AND instr(CAST(record AS TEXT),?2)>0 ORDER BY id LIMIT 257");
        try {
            Check(sqlite3_bind_int64(s,1,ticket.Before));
            var marker=Utf8.GetBytes(ticket.Tag);
            Check(sqlite3_bind_text(s,2,marker,marker.Length,new IntPtr(-1)));
            int rc;
            while((rc=sqlite3_step(s))==100) {
                if(list.Count>=256) throw new IOException(Messages.Pick("일치할 수 있는 작업이 너무 많습니다.","Too many potential matches."));
                long id=sqlite3_column_int64(s,0);
                int n=sqlite3_column_bytes(s,1);
                if(n<=0 || n>1024*1024) throw new IOException(Messages.Pick("작업 기록 크기가 유효하지 않습니다.","Invalid task record size."));
                var bytes=new byte[n]; Marshal.Copy(sqlite3_column_blob(s,1),bytes,0,n);
                var row=new JavaScriptSerializer().Deserialize<TaskRow>(Utf8.GetString(bytes));
                if(row==null || id!=row.id) throw new IOException(Messages.Pick("작업 ID가 일치하지 않습니다.","The task IDs do not match."));
                list.Add(row);
            }
            if(rc!=101) Check(rc);
        } finally { sqlite3_finalize(s); }
        return list;
    }
    public void Dispose() { if(db!=IntPtr.Zero) { sqlite3_close(db); db=IntPtr.Zero; } }
}

internal sealed class TaskRow {
    public long id { get;set; }
    public string submission_id { get;set; }
    public string title { get;set; }
    public string request { get;set; }
    public string state { get;set; }
    public string source { get;set; }
    public string reason { get;set; }
}
