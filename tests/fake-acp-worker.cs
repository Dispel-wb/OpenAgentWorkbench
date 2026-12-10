using System;
using Newtonsoft.Json.Linq;
internal static class FakeAcpWorker
{
    static void Write(JObject value) { Console.WriteLine(value.ToString(Newtonsoft.Json.Formatting.None)); }
    static void Reply(JObject frame, JObject value) { Write(new JObject { ["jsonrpc"]="2.0", ["id"]=frame["id"], ["result"]=value }); }
    static int Main(string[] args)
    {
        var scenario=Environment.GetEnvironmentVariable("WORKBENCH_ACP_SCENARIO")??"";
        if (Array.IndexOf(args,"--version")>=0) { Console.WriteLine("19.8.7 fixture"); return 0; }
        if (Array.IndexOf(args,"--help")>=0 && scenario=="probe-flood") { Console.WriteLine(new string('X',1024*1024)); return 0; }
        if (Array.IndexOf(args,"--help")>=0) { Console.WriteLine("--acp --experimental-acp acp agent stdio"); return 0; }
        string line;
        while((line=Console.ReadLine())!=null)
        {
            var frame=JObject.Parse(line); var method=(string)frame["method"];
            if(method=="initialize") {
                if(scenario=="setup-timeout") { System.Threading.Thread.Sleep(18000); continue; }
                if(scenario=="setup-permission") {
                    Write(new JObject { ["jsonrpc"]="2.0", ["id"]="early", ["method"]="session/request_permission", ["params"]=new JObject { ["sessionId"]="", ["options"]=new JArray(new JObject{["kind"]="allow_once",["optionId"]="early-grant"}) } });
                    var permission=JObject.Parse(Console.ReadLine()); if((string)permission["result"]?["outcome"]?["outcome"]!="cancelled") return 9;
                }
                Reply(frame,new JObject { ["protocolVersion"]=scenario=="version-mismatch"?2:1,["agentCapabilities"]=new JObject { ["loadSession"]=true } }); continue;
            }
            if(method=="session/new") { Reply(frame,new JObject { ["sessionId"]="fake-session" }); continue; }
            if(method=="session/load") { Reply(frame,new JObject()); continue; }
            if(method=="session/prompt")
            {
                if (frame["params"]?["prompt"]?.ToString().Contains("capacity-hold-fixture") == true) System.Threading.Thread.Sleep(5000);
                Write(new JObject { ["jsonrpc"]="2.0", ["id"]="permission-1", ["method"]="session/request_permission", ["params"]=new JObject {
                    ["sessionId"]="fake-session", ["options"]=new JArray(new JObject{["kind"]="allow_always",["optionId"]="always"},new JObject{["kind"]="allow_once",["optionId"]="once"}) } });
                var permission=JObject.Parse(Console.ReadLine());
                if((string)permission["result"]?["outcome"]?["optionId"]!="once") return 7;
                Write(new JObject { ["jsonrpc"]="2.0", ["method"]="session/update", ["params"]=new JObject { ["sessionId"]=scenario=="cross-session"?"foreign-session":"fake-session",["update"]=new JObject {
                    ["sessionUpdate"]="agent_message_chunk",["content"]=new JObject { ["type"]="text",["text"]="ACP 中文结果" } } } });
                Reply(frame,new JObject { ["stopReason"]="end_turn" });
            }
        }
        return 0;
    }
}
