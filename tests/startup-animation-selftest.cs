using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq.Expressions;
using System.Threading;
using System.Windows.Forms;
class StartupAnimationSelfTest {
 static int connectorCalls;
 public static object FailingConnector() { Interlocked.Increment(ref connectorCalls); Thread.Sleep(650); throw new InvalidOperationException("fixture startup failure"); }
 static void Pump(int ms) { var clock=Stopwatch.StartNew();while(clock.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(10);} }
 [STAThread] static int Main(string[] args) {
  try {
   Application.EnableVisualStyles();
   var assembly=Assembly.LoadFrom(args[0]);assembly.GetType("ClaudeCodeWorkbench.Bootstrap").GetMethod("InstallAssemblyResolver").Invoke(null,null);
   var root=Path.Combine(args[1],"fixture");Directory.CreateDirectory(root);var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   var paths=assembly.GetType("ClaudeCodeWorkbench.AppPaths");paths.GetField("<Data>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,root);
   var host=assembly.GetType("ClaudeCodeWorkbench.NativeHost");var animation=assembly.GetType("ClaudeCodeWorkbench.StartupAnimation");var cases=0;
   foreach(var dark in new[]{false,true}) foreach(var chinese in new[]{false,true}) {
    using(var form=new Form{ClientSize=new Size(1000,680),StartPosition=FormStartPosition.Manual,Location=new Point(60,60)}) {
     var frame=(Control)Activator.CreateInstance(animation,new object[]{dark,chinese});form.Controls.Add(frame);form.Show();Pump(140);
     var before=(int)animation.GetProperty("RenderedFrames",flags).GetValue(frame,null);var motion=(bool)animation.GetProperty("MotionEnabled",flags).GetValue(frame,null);
     Pump(180);
     var after=(int)animation.GetProperty("RenderedFrames",flags).GetValue(frame,null);if(motion&&after<=before)throw new Exception("Animation did not repaint on the UI message loop");
     using(var image=new Bitmap(frame.Width,frame.Height)){frame.DrawToBitmap(image,frame.ClientRectangle);image.Save(Path.Combine(args[1],"assistant-"+(dark?"dark":"light")+"-"+(chinese?"zh":"en")+".png"),ImageFormat.Png);}
     foreach(var stage in new[]{"host-ready","webview-start","document-loaded","shell-ready","connected"}){animation.GetMethod("SetStage",flags).Invoke(frame,new object[]{stage});Pump(15);if(string.IsNullOrEmpty(frame.AccessibleDescription))throw new Exception("No accessible live stage");}
     form.ClientSize=new Size(720,440);Pump(30);if(frame.Width!=form.ClientSize.Width||frame.Height!=form.ClientSize.Height)throw new Exception("Animation did not resize");
     var timer=(System.Windows.Forms.Timer)animation.GetField("_timer",flags).GetValue(frame);frame.Dispose();if(timer.Enabled)throw new Exception("Animation timer survived disposal");cases++;
    }
   }
   using(var form=(Form)Activator.CreateInstance(host,new object[]{null,false})) {
    var method=host.GetMethod("SetStartupConnector",flags);var delegateType=method.GetParameters()[0].ParameterType;
    var call=Expression.Call(typeof(StartupAnimationSelfTest).GetMethod("FailingConnector"));var connector=Expression.Lambda(delegateType,Expression.Convert(call,delegateType.GetGenericArguments()[0])).Compile();method.Invoke(form,new object[]{connector});
    form.Show();Pump(350);var frame=(Control)host.GetField("_coldStartFrame",flags).GetValue(form);
    if(!frame.Visible)throw new Exception("Startup animation not visible during Host connection");
    if((bool)animation.GetProperty("MotionEnabled",flags).GetValue(frame,null)&&(int)animation.GetProperty("RenderedFrames",flags).GetValue(frame,null)<2)throw new Exception("Host connection blocked animation");
    Pump(650);var recovery=(Panel)host.GetField("_recoveryPanel",flags).GetValue(form);if(recovery==null||!recovery.Visible)throw new Exception("Startup failure was hidden behind the animation");
    foreach(Control control in recovery.Controls)if(control is Button)((Button)control).PerformClick();Pump(150);if(connectorCalls<2)throw new Exception("Startup retry did not reconnect");form.Dispose();Pump(700);
   }
   if(File.Exists(Path.Combine(root,"ui-startup-snapshot.png")))throw new Exception("User screenshot was persisted");
   Console.WriteLine("PASS "+cases+" theme/language animations, repaint, live stages, resize, timer cleanup, slow Host and failure/retry");return 0;
  }catch(Exception error){Console.WriteLine(error);return 1;}
 }
}
