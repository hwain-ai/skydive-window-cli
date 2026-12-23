using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

internal static class VmTests {
    static int count;
    static void Check(bool ok,string label) {
        if(!ok)throw new Exception("VM test failed: "+label);
        count++;
    }
    static void Reject(params string[] words) {
        try {VmCommand.Parse(words);}
        catch(ArgumentException) {count++;return;}
        throw new Exception("Invalid VM request accepted");
    }
    static void Commands() {
        foreach(var s in new[]{"Skydive-QA","테스트 1","demo.vm","VM_3"})Check(VmCommand.ValidName(s),"valid VM");
        foreach(var s in new[]{null,"","..","--host","*.vm"," a","a.","a/2","a\" b","vm\tframe","a\\b",new string('a',65)})
            Check(!VmCommand.ValidName(s),"invalid VM");
        Check(VmCommand.Parse("key","Win+R").Keys.SequenceEqual(new[]{91,82}),"win+r");
        Check(VmCommand.Parse("key","ctrl+shift+f12").Keys.SequenceEqual(new[]{17,16,123}),"modifiers");
        Check(VmCommand.Parse("key","esc").Keys[0]==27,"escape");
        Check(VmCommand.Parse("move","0","767").Y==767 && VmCommand.Parse("click","1023","0").X==1023,"positions");
        Check(VmCommand.Parse("type","  문 장 ").Text=="  문 장 ","spaces preserved");
        Check(VmCommand.Parse("type",new string('x',100)).IsInput,"max text");
        Check(!VmCommand.Parse("frame").IsInput,"frame is read only");
        foreach(var s in new[]{"win+win","win+","ctrl+alt+delete","a+b","0x20","shift","f13","foo","ctrl++a"})Reject("key",s);
        foreach(var s in new[]{"a\nb","a\0","a\u2029b","xyz\tstatus","",new string('x',101)})Reject("type",s);
        Reject("frame","anything.png");Reject("start");Reject("--host");Reject("stop","other");
        Reject("click","0","768");Reject("move","1024","0");Reject("click","1.0","-2");
        Reject("type");Reject("exec","cmd");Reject("key","a","b");Reject("type","a","b");
    }
    static void Transport() {
        string name="QA-"+Guid.NewGuid().ToString("N");
        var server=SkyVm.Channel(name);
        string image=Convert.ToBase64String(new byte[1024*768*2+4]);
        var limit=Stopwatch.StartNew();
        int inputs=0;
        var fixture=Task.Run(()=>server.Serve(wire=>{
            var request=VmCommand.Parse(wire.Split('\t'));
            if(request.IsInput)inputs++;
            return request.Action=="frame"?image:request.Action;
        },()=>limit.ElapsedMilliseconds<16000));
        var client=SkyVm.Channel(name.ToLowerInvariant());
        Check(client.Exchange("status",3000)=="status","one connection");
        Check(SkyVm.Channel(name+"2").Exchange("status",100)==null,"different VM cannot use session");
        try { client.Exchange("click\t-1\t20");throw new Exception("Server accepted invalid input"); }
        catch(IOException){count++;}
        Check(client.Exchange("key\twin+r")=="key" && client.Exchange("type\tSample")=="type","multiple calls");
        Check(client.Exchange("frame")==image,"max frame response");
        Check(client.Exchange("stop")=="stop" && fixture.Wait(2000) && inputs==2,"stop and exact count");
        Check(client.Exchange("status",100)==null,"no auto restart");
    }
    public static int Main() {
        Commands();VmImageTests.Run();Transport();
        Console.WriteLine("PASS: "+count+" SkyVM checks and RGB565 image tests. No VM or elevation used.");
        return 0;
    }
}
