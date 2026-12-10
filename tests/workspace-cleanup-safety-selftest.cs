using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace ClaudeCodeWorkbench {
internal static class WorkspaceLayout {
 internal static string CliRoot;
 internal static string HarnessRoot(string h){return Path.Combine(CliRoot,h);}
 internal static bool IsInside(string r,string p){return Path.GetFullPath(p).StartsWith(Path.GetFullPath(r)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||Path.GetFullPath(p)==Path.GetFullPath(r);}
}
internal class CleanupTestJob { internal bool IsActive; internal string SessionId,Workspace; }
internal class CleanupTestStore { internal JArray ListQueue(string id,bool all){return new JArray();} internal JArray ListSchedules(bool all){return new JArray();} }
internal sealed partial class ApiServer {
 Dictionary<string,CleanupTestJob> _jobs=new Dictionary<string,CleanupTestJob>(); CleanupTestStore _eventStore=new CleanupTestStore();
 static Task<JToken> ReadBody(HttpListenerRequest r){throw new NotImplementedException();}
 static Task WriteJsonAsync(HttpListenerResponse r,JToken value){throw new NotImplementedException();}
 internal static void TestCleanup(string root) {
  WorkspaceLayout.CliRoot=Path.GetFullPath(Path.Combine(root,"cli")); var path=Path.GetFullPath(Path.Combine(WorkspaceLayout.HarnessRoot("claude"),"task"));Directory.CreateDirectory(path);
  SessionLifecycle.TagWorkspace(path,"session","claude"); var tag=JObject.Parse(File.ReadAllText(Path.Combine(path,".openagent-task.json")));
  Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);};
  check(ManagedCleanupPath(path,tag),"only correctly tagged direct managed child eligible");
  var outside=Path.Combine(root,"project");Directory.CreateDirectory(outside);check(!ManagedCleanupPath(outside,tag),"external projects rejected even with copied marker");
  var fingerprint=CleanupFingerprint(path);File.WriteAllText(Path.Combine(path,"user.txt"),"new work");check(CleanupFingerprint(path)!=fingerprint,"changed content invalidates preview");
  Directory.CreateDirectory(Path.Combine(path,".git"));bool rejected=false;try{CleanupFingerprint(path);}catch(InvalidOperationException){rejected=true;}check(rejected,"Git checkout rejected");
  var server=new ApiServer();check(!server.WorkspaceReferenced(path,"session"),"unreferenced directory eligible");
  SessionLifecycle.SaveSessions(new JArray(new JObject{["id"]="session",["archived"]=true,["workspace"]=path}));check(server.WorkspaceReferenced(path,"session"),"archived session protects workspace");
  SessionLifecycle.Delete("session",new JObject()); server._jobs["job"]=new CleanupTestJob{IsActive=true,SessionId="other",Workspace=Path.Combine(path,"child")};check(server.WorkspaceReferenced(path,"session"),"active job in nested directory protects workspace");
 }
}
class CleanupSafetyTest { static int Main(string[] args){try{AppPaths.Data=args[0];AppPaths.Messages=Path.Combine(args[0],"messages");AppPaths.SessionsFile=Path.Combine(args[0],"sessions.json");ApiServer.TestCleanup(args[0]);return 0;}catch(Exception ex){Console.WriteLine(ex.GetType().Name+": "+ex.Message);Console.WriteLine(ex.StackTrace);return 1;}} }
}
