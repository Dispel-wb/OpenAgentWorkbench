using System;
using System.IO;
using System.Reflection;
using System.Drawing.Imaging;
using System.Windows.Forms;
class ColdFrameSelfTest {
 [STAThread] static int Main(string[] args) {
  try {
   var assembly=Assembly.LoadFrom(args[0]);
   assembly.GetType("ClaudeCodeWorkbench.Bootstrap").GetMethod("InstallAssemblyResolver").Invoke(null,null);
   var root=Path.Combine(args[1],"fixture");Directory.CreateDirectory(root);
   var paths=assembly.GetType("ClaudeCodeWorkbench.AppPaths");
   paths.GetField("<Data>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,root);
   var host=assembly.GetType("ClaudeCodeWorkbench.NativeHost");
   foreach(var theme in new[]{"light","dark"}) {
    File.WriteAllText(Path.Combine(root,"settings.json"),"{\"language\":\"zh-CN\",\"theme\":\""+theme+"\",\"model\":\"PRIVATE_MODEL_NOT_FOR_FRAME\"}");
    using(var form=(Form)Activator.CreateInstance(host,new object[]{null,false})) {
     var frame=(PictureBox)host.GetField("_coldStartFrame",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
     if(frame==null||frame.Image==null||frame.Image.Width!=1240||frame.Image.Height!=780)throw new Exception("Static empty frame was not generated");
     frame.Image.Save(Path.Combine(args[1],"cold-frame-"+theme+".png"),ImageFormat.Png);
     if(File.Exists(Path.Combine(root,"ui-startup-snapshot.png")))throw new Exception("User screenshot was persisted");
    }
   }
   Console.WriteLine("PASS fixed empty cold frame in light/dark, no private capture cache");return 0;
  } catch(Exception error){Console.WriteLine(error);return 1;}
 }
}
