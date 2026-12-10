using System;
using System.Text;
using System.Runtime.InteropServices;
public static class VisibleWindowFixture {
 delegate bool Callback(IntPtr w,IntPtr p);
 [DllImport("user32.dll")] static extern bool EnumWindows(Callback c,IntPtr p);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w,StringBuilder s,int n);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr w,int n);
 public static IntPtr Find(uint pid) { IntPtr found=IntPtr.Zero; EnumWindows((w,p)=>{uint owner; GetWindowThreadProcessId(w,out owner);var title=new StringBuilder(512);GetWindowText(w,title,512);if(owner==pid&&(title.ToString()=="Claude Code 中文工作台"||title.ToString()=="Open Agent 中文工作台")){found=w;return false;}return true;},IntPtr.Zero);return found; }
}
