using System;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json.Linq;
namespace ClaudeCodeWorkbench {
internal static class EditionInfo { internal const string StorageId="OpenAgentTest"; }
internal static class ProviderStore { internal static string NowIso(){return DateTimeOffset.UtcNow.ToString("o");} }
class TaskApplyPolicyTest {
 static string Git(string root,string args,bool fail=false){var p=Process.Start(new ProcessStartInfo("git",args){WorkingDirectory=root,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true});var result=p.StandardOutput.ReadToEnd();var error=p.StandardError.ReadToEnd();p.WaitForExit();if(p.ExitCode!=0&&!fail)throw new Exception(error);return result.Trim();}
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
 static int Main(string[] args){try{
  var root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);AppPaths.Runs=Path.Combine(root,"runs");var source=Path.Combine(root,"repo");var worker=Path.Combine(root,"worker");Directory.CreateDirectory(source);
  Git(source,"init");Git(source,"config user.name Audit-Test-User");Git(source,"config user.email audit@example.invalid");Git(source,"config commit.gpgsign false");Git(source,"config core.autocrlf false");File.WriteAllText(Path.Combine(source,"file.txt"),"original\n");Git(source,"add .");Git(source,"commit -m initial");Git(source,"worktree add --detach \""+worker+"\" HEAD");
  var run=Path.Combine(AppPaths.Runs,"job");Directory.CreateDirectory(run);var descriptor=new JObject{["kind"]="git-worktree",["sourceWorkspace"]=source,["workerWorkspace"]=worker,["worktreeRoot"]=worker,["repoRoot"]=source,["baseCommit"]=Git(worker,"rev-parse HEAD"),["applyJournal"]=new JArray()};JsonUtil.WriteAtomic(Path.Combine(run,"isolation.json"),descriptor);
  var hooks=Path.Combine(root,"hooks");Directory.CreateDirectory(hooks);File.WriteAllText(Path.Combine(hooks,"pre-commit"),"#!/bin/sh\nexit 1\n");Git(source,"config core.hooksPath \""+hooks.Replace('\\','/')+"\"");File.WriteAllText(Path.Combine(worker,"file.txt"),"changed\n");var originalHead=Git(worker,"rev-parse HEAD");bool rejected=false;try{TaskWorkspaceManager.Apply("job",new JArray());}catch(InvalidOperationException){rejected=true;}Check(rejected,"configured rejecting hook is honored");Check(File.ReadAllText(Path.Combine(source,"file.txt"))=="original\n"&&Git(worker,"rev-parse HEAD")==originalHead,"hook failure rolls back source and preserves task baseline");
  File.WriteAllText(Path.Combine(hooks,"pre-commit"),"#!/bin/sh\nexit 0\n");TaskWorkspaceManager.Apply("job",new JArray());Check(Git(worker,"log -1 --format=%an|%ae")=="Audit-Test-User|audit@example.invalid","explicit apply preserves configured user identity");Check(File.ReadAllText(Path.Combine(source,"file.txt"))=="changed\n","successful explicit apply copies reviewed change");
  Git(source,"config commit.gpgsign true");Git(source,"config gpg.program definitely-missing-signing-program");File.WriteAllText(Path.Combine(worker,"file.txt"),"signed change\n");rejected=false;try{TaskWorkspaceManager.Apply("job",new JArray());}catch(InvalidOperationException){rejected=true;}Check(rejected,"configured signing failure is honored");Check(File.ReadAllText(Path.Combine(source,"file.txt"))=="changed\n","signing failure rolls back source");return 0;
 }catch(Exception e){Console.WriteLine(e.ToString());return 1;}}
}}
