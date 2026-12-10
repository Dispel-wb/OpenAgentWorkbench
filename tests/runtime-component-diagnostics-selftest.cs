using System;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
class RuntimeDiagnosticsTest {
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
 static JObject Invoke(MethodInfo method,params object[] args){return (JObject)method.Invoke(null,args);}
 static int Main(string[] args){if(args.Length==1&&args[0]=="--version"){Console.WriteLine("v20.0.0");return 0;}try{
  var root=Path.GetFullPath(args[1]);Directory.CreateDirectory(root);Environment.SetEnvironmentVariable("CLAUDE_GUI_WORKSPACE",root);Environment.SetEnvironmentVariable("CLAUDE_GUI_ROOT",Path.Combine(root,"install"));Environment.SetEnvironmentVariable("CLAUDE_GUI_STORAGE_CONFIG",Path.Combine(root,"storage.json"));
  var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));var flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;assembly.GetType("ClaudeCodeWorkbench.AppPaths",true).GetMethod("Initialize",flags).Invoke(null,null);
  var type=assembly.GetType("ClaudeCodeWorkbench.AgentWorkerSdk",true);var dsh=type.GetMethod("DshDiagnostics",flags);var self=Assembly.GetExecutingAssembly().Location;
  var missing=Invoke(dsh,"","",false);Check((string)missing["diagnosticCode"]=="dsh_cli_missing"&&((JArray)missing["missingComponents"]).Count==2,"DSH missing CLI and Node independently identified");
  var package=Path.Combine(root,"dsh");Directory.CreateDirectory(Path.Combine(package,"lib"));var entry=Path.Combine(package,"lib","bin.js");File.WriteAllText(entry,"fixture");
  Check((string)Invoke(dsh,entry,"",false)["diagnosticCode"]=="node_missing","DSH missing Node distinguished from CLI");
  var manifest=new JObject{["name"]="wrong-package",["version"]="0.2.0-rc.2"};var manifestPath=Path.Combine(package,"package.json");File.WriteAllText(manifestPath,manifest.ToString());Check((string)Invoke(dsh,entry,self,false)["diagnosticCode"]=="dsh_package_invalid","DSH wrong package identity diagnosed");
  manifest["name"]="@deepseek-ai/dsh";File.WriteAllText(manifestPath,manifest.ToString());Check((string)Invoke(dsh,entry,self,false)["diagnosticCode"]=="dsh_sdk_capability_missing","DSH missing SDK dependency diagnosed");
  manifest["dependencies"]=new JObject{["@deepseek-ai/dsh-sdk-app"]="fixture"};File.WriteAllText(manifestPath,manifest.ToString());var old=Invoke(dsh,entry,self,false);Check((string)old["diagnosticCode"]=="dsh_version_profile_unverified"&&old["requiredCapabilities"] is JArray,"DSH 0.2.0 is explicitly unverified with required capabilities");
  manifest["version"]="0.2.1-rc.2";File.WriteAllText(manifestPath,manifest.ToString());Check((bool)Invoke(dsh,entry,self,false)["available"],"tested DSH profile recognized");Check((string)Invoke(dsh,entry,self,true)["diagnosticCode"]=="node_version_unsupported","old Node version distinguished from SDK errors");
  var pi=type.GetMethod("PiDiagnostics",flags);var piRoot=Path.Combine(root,"pi");Directory.CreateDirectory(Path.Combine(piRoot,"dist","bundle"));var piEntry=Path.Combine(piRoot,"dist","bundle","cli.js");File.WriteAllText(piEntry,"fixture");File.WriteAllText(Path.Combine(piRoot,"package.json"),new JObject{["name"]="@earendil-works/pi-coding-agent",["version"]="1.3.0"}.ToString());
  var settingsPath=Path.Combine(root,".claude-gui-v2","settings.json");File.WriteAllText(settingsPath,new JObject{["piEntry"]=piEntry,["nodeExecutable"]=self}.ToString());Check((string)Invoke(pi,false)["diagnosticCode"]=="pi_policy_missing","Pi missing permission policy distinguished from CLI and Node");File.WriteAllText(Path.Combine(piRoot,"workbench-policy.mjs"),"fixture");Check((bool)Invoke(pi,false)["available"],"Pi tested profile and permission policy recognized");Check((string)Invoke(pi,true)["diagnosticCode"]=="node_version_unsupported","Pi unsupported Node version diagnosed");return 0;
 }catch(Exception e){Console.WriteLine(e.ToString());return 1;}}
}
