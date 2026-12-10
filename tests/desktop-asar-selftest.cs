using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Diagnostics;
using Newtonsoft.Json.Linq;
namespace ClaudeCodeWorkbench {
class DesktopAsarTest {
 const string Entry="node_modules/@deepseek-ai/dsh/lib/bin.js";
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
 static void Reject(Action a,string label){bool rejected=false;try{a();}catch{rejected=true;}Check(rejected,label);}
 static JObject Tree(){return JObject.Parse("{\"files\":{\"node_modules\":{\"files\":{\"@deepseek-ai\":{\"files\":{\"dsh\":{\"files\":{\"lib\":{\"files\":{\"bin.js\":{\"size\":5,\"offset\":\"0\"}}}}}}}}}}}");}
 static void Write(string path,JObject header,byte[] data){var json=Encoding.UTF8.GetBytes(header.ToString(Newtonsoft.Json.Formatting.None));var padded=(json.Length+3)/4*4;using(var output=new BinaryWriter(File.Create(path))){output.Write((uint)4);output.Write((uint)(8+padded));output.Write((uint)(4+padded));output.Write(json.Length);output.Write(json);output.Write(new byte[padded-json.Length]);output.Write(data);}}
 static string Hash(string value){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();}
 static int Main(string[] args){try{
  var root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);AppPaths.Data=Path.Combine(root,"data");AppPaths.SettingsFile=Path.Combine(root,"settings.json");var archive=Path.Combine(root,"app.asar");var header=Tree();Write(archive,header,Encoding.UTF8.GetBytes("hello"));
  Check(DesktopAsar.HasFile(archive,Entry)&&!DesktopAsar.HasFile(archive,"missing/deep"),"ASAR entry detection handles missing intermediate directories");
  var extracted=DesktopAsar.ExtractDsh(archive);Check(File.ReadAllText(extracted)=="hello","packed ASAR extraction is byte-consistent");Check(DesktopAsar.ExtractDsh(archive)==extracted,"verified extraction cache may be selected repeatedly");
  File.WriteAllText(extracted,"evil!");Reject(()=>DesktopAsar.ExtractDsh(archive),"modified cache executable rejected");
  var cache=Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(extracted)))));var originPath=Path.Combine(cache,"workbench-origin.json");var origin=JObject.Parse(File.ReadAllText(originPath));origin["files"][Entry]["sha256"]=Hash("evil!");File.WriteAllText(originPath,origin.ToString());Reject(()=>DesktopAsar.ExtractDsh(archive),"modified cache plus forged file manifest rejected against original source");
  header=Tree();((JObject)header["files"])[".."] = new JObject{["size"]=0,["offset"]="0"};Write(archive,header,Encoding.UTF8.GetBytes("hello"));Reject(()=>DesktopAsar.ExtractDsh(archive),"parent path traversal rejected");
  header=Tree();((JObject)header["files"])["NUL.txt"] = new JObject{["size"]=0,["offset"]="0"};Write(archive,header,Encoding.UTF8.GetBytes("hello"));Reject(()=>DesktopAsar.ExtractDsh(archive),"Windows device filename rejected");
  header=Tree();((JObject)header["files"])["link"] = new JObject{["link"]=Entry};Write(archive,header,Encoding.UTF8.GetBytes("hello"));Reject(()=>DesktopAsar.ExtractDsh(archive),"ASAR symbolic link rejected");
  header=Tree();((JObject)header["files"])["huge"] = new JObject{["size"]=129L*1024*1024,["offset"]="0"};Write(archive,header,Encoding.UTF8.GetBytes("hello"));Reject(()=>DesktopAsar.ExtractDsh(archive),"oversized entry rejected before allocation");
  header=Tree();((JObject)header["files"])["external.node"] = new JObject{["size"]=5,["unpacked"]=true,["integrity"]=new JObject{["algorithm"]="SHA256",["hash"]=Hash("addon")}};Write(archive,header,Encoding.UTF8.GetBytes("hello"));var unpacked=archive+".unpacked";Directory.CreateDirectory(unpacked);File.WriteAllText(Path.Combine(unpacked,"external.node"),"addon");var next=DesktopAsar.ExtractDsh(archive);var nextCache=Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(next)))));Check(File.ReadAllText(Path.Combine(nextCache,"external.node"))=="addon","external native dependency copied and integrity verified");
  File.WriteAllText(Path.Combine(unpacked,"external.node"),"wrong");Reject(()=>DesktopAsar.ExtractDsh(archive),"external dependency integrity mismatch rejected");
  var malformed=File.ReadAllBytes(archive);malformed[8]=0;File.WriteAllBytes(archive,malformed);Reject(()=>DesktopAsar.ExtractDsh(archive),"malformed ASAR pickle rejected");
  var desktop=Path.Combine(root,"TRAE");Directory.CreateDirectory(desktop);File.WriteAllText(Path.Combine(desktop,"traecli.exe"),"synthetic GUI");Check(DesktopAgentDiscovery.FindBundledEntry(desktop,"traecli.exe")=="","root desktop GUI is never accepted as worker");Directory.CreateDirectory(Path.Combine(desktop,"resources","cli"));File.WriteAllText(Path.Combine(desktop,"resources","cli","traecli.exe"),"synthetic CLI");Check(DesktopAgentDiscovery.FindBundledEntry(desktop,"traecli.exe").EndsWith("resources\\cli\\traecli.exe"),"TRAE nested CLI entry discovered without execution");
  header=Tree();((JObject)header["files"])["external.node"] = new JObject{["size"]=5,["unpacked"]=true};Write(archive,header,Encoding.UTF8.GetBytes("hello"));var clean=DesktopAsar.ExtractDsh(archive);DesktopAsar.ValidateSelectedEntry(clean,archive);Check(true,"persisted cache entry revalidated against live source");Reject(()=>DesktopAsar.ValidateSelectedEntry(clean,""),"cache without bound source archive rejected");
  var link=Path.Combine(root,"junction");using(var process=Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"cmd.exe"),"/c mklink /J \""+link+"\" \""+root+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})){process.StandardOutput.ReadToEnd();process.StandardError.ReadToEnd();process.WaitForExit();Check(process.ExitCode==0,"synthetic NTFS junction fixture created");}Check(DesktopAgentDiscovery.HasLink(Path.Combine(link,"app.asar")),"filesystem junction ancestor recognized");Reject(()=>DesktopAsar.ExtractDsh(Path.Combine(link,"app.asar")),"filesystem junction archive rejected");Directory.Delete(link);
  Console.WriteLine("Desktop discovery only reads install metadata; no agent was executed.");return 0;
 }catch(Exception e){Console.WriteLine(e.ToString());return 1;}}
}}
