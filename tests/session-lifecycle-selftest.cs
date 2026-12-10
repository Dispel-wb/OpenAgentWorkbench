using System;
using System.IO;
using Newtonsoft.Json.Linq;
namespace ClaudeCodeWorkbench {
internal static class AppPaths { public static string Data, SessionsFile, Messages, Runs, SettingsFile; }
internal static class JsonUtil {
 public static JObject ObjectOrEmpty(JToken v){return v as JObject??new JObject();}
 public static JToken Read(string p,JToken fallback) { return File.Exists(p)?JToken.Parse(File.ReadAllText(p)):fallback.DeepClone(); }
 public static void WriteAtomic(string p,JToken v) { Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p,v.ToString()); }
}
class SessionLifecycleTest {
 static void Check(bool ok,string label) { if(!ok)throw new Exception(label); Console.WriteLine("PASS "+label); }
 static int Main(string[] args) {
  AppPaths.Data=args[0]; AppPaths.SessionsFile=Path.Combine(args[0],"sessions.json"); AppPaths.Messages=Path.Combine(args[0],"messages");
  Directory.CreateDirectory(AppPaths.Messages);
  var s=new JObject { ["id"]="gui",["claudeSessionId"]="core",["archived"]=true };
  JsonUtil.WriteAtomic(AppPaths.SessionsFile,new JArray(s));
  JsonUtil.WriteAtomic(Path.Combine(AppPaths.Messages,"gui.json"),JArray.Parse("[{\"id\":\"message\",\"variants\":[{\"claudeSessionId\":\"variant\"}]}]"));
  Check(SessionLifecycle.Hidden("gui")&&SessionLifecycle.Hidden("core")&&SessionLifecycle.Hidden("variant"),"archive suppresses GUI core and variant aliases");
  Check(!SessionLifecycle.Hidden("variant",true),"explicit archive preview available");
  SessionLifecycle.SaveSessions(new JArray(new JObject{["id"]="gui",["claudeSessionId"]="core",["archived"]=false}));
  Check(SessionLifecycle.Hidden("core"),"stale save cannot restore archive");
  SessionLifecycle.Restore("gui"); Check(!SessionLifecycle.Hidden("core"),"explicit restore works");
  SessionLifecycle.Delete("gui",new JObject());
  Check(SessionLifecycle.Deleted("gui")&&SessionLifecycle.Deleted("core")&&SessionLifecycle.Deleted("variant"),"durable delete discovers aliases from server messages");
  Check(SessionLifecycle.Hidden("variant",true),"archive preview cannot bypass deletion");
  SessionLifecycle.SaveSessions(new JArray(new JObject{["id"]="differentGui",["claudeSessionId"]="variant"}));
  Check(SessionLifecycle.Sessions().Count==0,"stale core reimport cannot resurrect session");
  bool rejected=false;try{SessionLifecycle.Restore("gui");}catch(InvalidOperationException){rejected=true;}Check(rejected,"deleted restore rejected");
  JsonUtil.WriteAtomic(AppPaths.SessionsFile,new JArray(new JObject { ["id"]="live",["claudeSessionId"]="live-core" },new JObject { ["id"]="archive2",["claudeSessionId"]="archive-core",["archived"]=true }));
  JsonUtil.WriteAtomic(Path.Combine(AppPaths.Messages,"live.json"),JArray.Parse("[{\"variants\":[{\"claudeSessionId\":\"live-variant\"}]}]"));
  var visible=SessionLifecycle.RegisteredTranscriptIds();
  Check(visible.Contains("live-core")&&visible.Contains("live-variant"),"registered core and answer variants remain searchable");
  Check(!visible.Contains("legacy-deleted")&&!visible.Contains("foreign-cli"),"unregistered old deleted and foreign CLI histories stay hidden without tombstones");
  Check(!visible.Contains("archive-core")&&SessionLifecycle.RegisteredTranscriptIds(true).Contains("archive-core"),"archive accessible only through explicit registered preview");
  Check(!SessionLifecycle.RegisteredTranscriptIds(true).Contains("core"),"registered preview cannot restore deleted core");
  var placeholder=new JObject { ["id"]="initial",["started"]=false };
  Check(SessionLifecycle.IsUnsentPlaceholder(placeholder,false,false),"unsent legacy initializer hidden without deleting its record");
  JsonUtil.WriteAtomic(Path.Combine(AppPaths.Messages,"initial.json"),new JArray());
  Check(SessionLifecycle.IsUnsentPlaceholder(placeholder,false,false),"verified empty message file is an initializer");
  JsonUtil.WriteAtomic(Path.Combine(AppPaths.Messages,"initial.json"),new JArray(new JObject{["role"]="user",["text"]="real message"}));
  Check(!SessionLifecycle.IsUnsentPlaceholder(placeholder,false,false),"real message under a default title remains visible");
  File.WriteAllText(Path.Combine(AppPaths.Messages,"initial.json"),"broken");
  Check(!SessionLifecycle.IsUnsentPlaceholder(placeholder,false,false),"unknown corrupt history is not silently hidden");
  Check(!SessionLifecycle.IsUnsentPlaceholder(placeholder,true,false)&&!SessionLifecycle.IsUnsentPlaceholder(placeholder,false,true),"native history and existing work remain visible");
  placeholder["publishedAt"]="2026-10-25T00:00:00Z";Check(!SessionLifecycle.IsUnsentPlaceholder(placeholder,false,false),"submitted initializer is visible after publication");
  File.WriteAllText(Path.Combine(args[0],"deleted-sessions.json"),"broken"); rejected=false;try{SessionLifecycle.Hidden("core");}catch{rejected=true;}Check(rejected,"corrupt lifecycle state fails closed");
  return 0;
 }
}}
