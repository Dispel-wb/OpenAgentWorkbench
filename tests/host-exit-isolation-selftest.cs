using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
internal static class HostExitIsolationSelfTest {
 [STAThread] static int Main(string[] args) {
  try {
   var root=Path.GetFullPath(args[1]);Directory.CreateDirectory(root);
   Environment.SetEnvironmentVariable("CLAUDE_GUI_WORKSPACE",root);
   Environment.SetEnvironmentVariable("CLAUDE_GUI_ROOT",root);
   Environment.SetEnvironmentVariable("CLAUDE_GUI_TEST_MODE","1");
   Environment.SetEnvironmentVariable("CLAUDE_GUI_MUTEX_SCOPE","exit-test-"+Guid.NewGuid().ToString("N"));
   var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
   assembly.GetType("ClaudeCodeWorkbench.Bootstrap").GetMethod("InstallAssemblyResolver").Invoke(null,null);
   assembly.GetType("ClaudeCodeWorkbench.AppPaths").GetMethod("Initialize").Invoke(null,null);
   var server=Activator.CreateInstance(assembly.GetType("ClaudeCodeWorkbench.ApiServer"));
   var type=assembly.GetType("ClaudeCodeWorkbench.NativeHost");var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   var form=(Form)Activator.CreateInstance(type,new object[]{server,true});
   var tray=(NotifyIcon)type.GetField("_tray",flags).GetValue(form);
   bool exposed=tray.Visible;bool legacy=args.Length>2&&args[2]=="legacy";
   if(exposed!=legacy)throw new Exception("Unexpected isolated test tray visibility: "+exposed);
   form.Show();Application.DoEvents();
   tray.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(x=>x.Text=="完全退出").PerformClick();
   Application.DoEvents();
   var log=File.ReadAllText(Path.Combine(root,".claude-gui-v2","native-runtime.log"));
   if(!log.Contains("FormClosing reason=UserClosing allowExit=True"))throw new Exception("Tray exit did not reproduce recorded close path");
   if(!legacy&&(!log.Contains("origin=tray-menu")||!log.Contains("ExitRequested")))throw new Exception("Tray exit origin missing");
   // Normal background instances keep their tray, even when no UI is open.
   Environment.SetEnvironmentVariable("CLAUDE_GUI_TEST_MODE","0");
   using(var normal=(Form)Activator.CreateInstance(type,new object[]{server,true})) {
    var normalTray=(NotifyIcon)type.GetField("_tray",flags).GetValue(normal);
    if(!normalTray.Visible)throw new Exception("Normal background tray was hidden");
   }
   if(!legacy) {
    Environment.SetEnvironmentVariable("CLAUDE_GUI_TEST_MODE","1");
    var updating=(Form)Activator.CreateInstance(type,new object[]{server,true});
    updating.Show();Application.DoEvents();
    type.GetMethod("BeginUpdateExit").Invoke(updating,new object[]{200});
    var deadline=DateTime.UtcNow.AddSeconds(3);
    while(!updating.IsDisposed&&DateTime.UtcNow<deadline){Application.DoEvents();System.Threading.Thread.Sleep(20);}
    if(!updating.IsDisposed)throw new Exception("Update exit timer did not close Host");
    log=File.ReadAllText(Path.Combine(root,".claude-gui-v2","native-runtime.log"));
    if(!log.Contains("origin=update-apply"))throw new Exception("Update exit origin missing");
   }
   File.WriteAllText(Path.Combine(root,"result.txt"),"PASS legacy="+legacy+" isolatedTrayVisible="+exposed+" normalTrayVisible=True\n"+log);
   Console.WriteLine("PASS isolated test tray, normal tray, reproduced exit path and origin");return 0;
  }catch(Exception error){Console.Error.WriteLine(error);return 1;}
 }
}
