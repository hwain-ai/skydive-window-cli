using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

// Local-only transport. The installed executable and Windows login must match at both ends.
internal sealed class LocalChannel {
    const int Limit=8192;
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    static readonly int DesktopId=Process.GetCurrentProcess().SessionId;
    internal static readonly string Image=Process.GetCurrentProcess().MainModule.FileName;
    readonly string Name;
    readonly int ReplyLimit;
    internal LocalChannel(string scope,int replyLimit=Limit) {
        Name=scope+"-"+DesktopId+"-"+typeof(LocalChannel).Module.ModuleVersionId.ToString("N");
        ReplyLimit=replyLimit;
    }
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle h,out int pid);
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle h,out int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder file,ref int size);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr process);
    [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int pid,out int session);

    static void VerifyPeer(PipeStream pipe,bool host) {
        int pid,session;
        bool known=host ? GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid)
                        : GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid);
        if(!known || !ProcessIdToSessionId(pid,out session) || session!=DesktopId)
            throw new IOException(Messages.Pick("같은 Windows 세션에서만 연결할 수 있습니다.","Only connections from the same Windows session are allowed."));
        var p=OpenProcess(0x1000,false,pid);
        if(p==IntPtr.Zero)throw new IOException(Messages.Pick("세션 프로세스를 확인하지 못했습니다.","Could not verify the session process."));
        try {
            int length=32768;
            var path=new StringBuilder(length);
            if(!QueryFullProcessImageName(p,0,path,ref length) ||
               !String.Equals(path.ToString(),Image,StringComparison.OrdinalIgnoreCase))
                throw new IOException(Messages.Pick("같은 경로의 실행 파일만 연결할 수 있습니다.","Use the same executable at the same path."));
        } finally {CloseHandle(p);}
    }
    NamedPipeServerStream Listen() {
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        var network=new SecurityIdentifier(WellKnownSidType.NetworkSid,null);
        acl.AddAccessRule(new PipeAccessRule(network,PipeAccessRights.FullControl,AccessControlType.Deny));
        using(var user=WindowsIdentity.GetCurrent()) {
            // Only this user. VerifyPeer separately requires this interactive session and executable.
            acl.AddAccessRule(new PipeAccessRule(user.User,PipeAccessRights.ReadWrite,AccessControlType.Allow));
        }
        return new NamedPipeServerStream(Name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,Limit,Limit,acl);
    }
    static void Write(PipeStream pipe,string value,int limit=Limit) {
        var message=Utf8.GetBytes(value);
        if(message.Length<1 || message.Length>limit)throw new IOException(Messages.Pick("세션 메시지 길이 오류","Invalid session message length."));
        var bytes=new byte[message.Length+4];
        BitConverter.GetBytes(message.Length).CopyTo(bytes,0);
        message.CopyTo(bytes,4);
        if(!pipe.WriteAsync(bytes,0,bytes.Length).Wait(3000)) throw new IOException(Messages.Pick("세션 전송 시간 초과","Timed out sending a session message."));
    }
    static byte[] ReadBytes(PipeStream pipe,int size,int timeout,int limit=Limit) {
        if(size<1 || size>limit)throw new IOException(Messages.Pick("세션 메시지 길이 오류","Invalid session message length."));
        var bytes=new byte[size];
        var timer=Stopwatch.StartNew();
        int n=0;
        while(n<size) {
            var read=pipe.ReadAsync(bytes,n,size-n);
            if(!read.Wait(Math.Max(0,timeout-(int)timer.ElapsedMilliseconds))) throw new IOException(Messages.Pick("세션 응답 시간 초과","Timed out waiting for the session to respond."));
            if(read.Result==0)throw new EndOfStreamException(Messages.Pick("세션 연결이 끊어졌습니다.","The session disconnected."));
            n+=read.Result;
        }
        return bytes;
    }
    static string Read(PipeStream pipe,int timeout,int limit=Limit) {
        int size=BitConverter.ToInt32(ReadBytes(pipe,4,timeout),0);
        return Utf8.GetString(ReadBytes(pipe,size,5000,limit));
    }
    internal string Exchange(string request,int connectMs=300) {
        using(var pipe=new NamedPipeClientStream(".",Name,PipeAccessRights.ReadWrite,PipeOptions.Asynchronous,
                TokenImpersonationLevel.Identification,HandleInheritability.None)) {
            try {pipe.Connect(connectMs);}
            catch(TimeoutException){return null;}
            VerifyPeer(pipe,false);
            Write(pipe,request);
            string reply=Read(pipe,20000,ReplyLimit);
            Write(pipe,"ack");
            if(reply.StartsWith("error ",StringComparison.Ordinal))throw new IOException(reply.Substring(6));
            return reply;
        }
    }
    internal void Serve(Func<string,string> handler,Func<bool> active) {
        using(var pipe=Listen()) {
            while(active()) {
                var wait=pipe.WaitForConnectionAsync();
                while(!wait.Wait(500)) if(!active())return;
                if(!active())return;
                try {
                    VerifyPeer(pipe,true);
                    string command=Read(pipe,3000);
                    if(!active())return;
                    string result;
                    try { result=handler(command); }
                    catch(Exception ex){result="error "+ex.Message;}
                    Write(pipe,result,ReplyLimit);
                    // Do not disconnect before the client has read the reply.
                    if(command=="stop") { try { Read(pipe,1000); } catch(Exception ex){Console.Error.WriteLine(ex.Message);} return; }
                    if(Read(pipe,1000)!="ack")throw new IOException(Messages.Pick("잘못된 응답 확인입니다.","Invalid acknowledgement."));
                } catch(IOException ex){Console.Error.WriteLine(ex.Message);}
                catch(AggregateException ex){Console.Error.WriteLine(ex.GetBaseException().Message);}
                catch(DecoderFallbackException ex){Console.Error.WriteLine(ex.Message);}
                finally {if(pipe.IsConnected)pipe.Disconnect();}
            }
        }
    }
}
