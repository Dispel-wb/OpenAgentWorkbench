param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.Net.Http
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class TransferDialogFixture {
 public delegate bool EnumCallback(IntPtr window,IntPtr parameter);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback,IntPtr parameter);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder text,int capacity);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder text,int capacity);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);
 public static bool CancelOwnedDialog(uint process,string caption) {
  bool found=false;EnumWindows((window,ignored)=>{uint owner;GetWindowThreadProcessId(window,out owner);if(owner!=process)return true;
   var text=new StringBuilder(512);GetWindowText(window,text,text.Capacity);var kind=new StringBuilder(128);GetClassName(window,kind,kind.Capacity);if(text.ToString()!=caption&&!(caption=="@folder"&&kind.ToString()=="#32770"))return true;
   found=PostMessage(window,0x0010,IntPtr.Zero,IntPtr.Zero);return false;},IntPtr.Zero);return found;
 }
}
'@
$root=Join-Path ([IO.Path]::GetTempPath()) ('transfer-dialog-fixture-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$start=[Diagnostics.ProcessStartInfo]::new([IO.Path]::GetFullPath($Executable),'--host')
$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.WorkingDirectory=$root
$start.Environment['CLAUDE_GUI_WORKSPACE']=$root;$start.Environment['CLAUDE_GUI_ROOT']=$root;$start.Environment['CLAUDE_GUI_TEST_MODE']='1';$start.Environment['CLAUDE_GUI_MUTEX_SCOPE']='transfer-dialog-'+[guid]::NewGuid().ToString('N')
$hostProcess=[Diagnostics.Process]::Start($start);$client=[Net.Http.HttpClient]::new()
try{
 $deadline=(Get-Date).AddSeconds(25);$state=$null
 do{Start-Sleep -Milliseconds 100;try{$state=Get-Content (Join-Path $root '.claude-gui-v2/runtime-state.json') -Raw|ConvertFrom-Json}catch{}}while(($null-eq$state-or$state.state-ne'running')-and(Get-Date)-lt$deadline)
 if($null-eq$state-or$state.state-ne'running'){throw 'Transfer dialog test host failed to start'}
 $plain=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($state.authProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
 $client.DefaultRequestHeaders.Add('X-Desktop-Secret',[Text.Encoding]::UTF8.GetString($plain));$client.DefaultRequestHeaders.Add('X-Workbench-Protocol','2')
 $base="http://127.0.0.1:$($state.port)"
 foreach($case in @(@('/api/storage/export','{}','转出工作台数据包'),@('/api/storage/import','{}','转入工作台数据包'),@('/api/storage','{"mode":"choose"}','@folder'))){
  $content=[Net.Http.StringContent]::new($case[1],[Text.Encoding]::UTF8,'application/json');$pending=$client.PostAsync(($base+$case[0]),$content)
  $closed=$false;$deadline=(Get-Date).AddSeconds(12)
  do{Start-Sleep -Milliseconds 100;$closed=[TransferDialogFixture]::CancelOwnedDialog([uint32]$hostProcess.Id,$case[2])}while(-not$closed-and-not$pending.IsCompleted-and(Get-Date)-lt$deadline)
  if(-not$closed){throw ('Native dialog did not open with expected ownership/title: '+$case[2])}
  if(-not$pending.Wait(10000)){throw 'Cancelling native dialog did not complete the API request'}
  $response=$pending.Result;$body=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult()|ConvertFrom-Json
  if(-not$response.IsSuccessStatusCode-or-not$body.cancelled){throw 'Native picker cancellation was not propagated safely'}
  $content.Dispose();$response.Dispose()
 }
 [pscustomobject]@{NativeZipSaveWindow='PASS';NativeZipOpenWindow='PASS';NativeFolderWindow='PASS';CancelRoundtrip='PASS';UserFilesWritten=$false;OnlyOwnedTestWindowsControlled=$true}|ConvertTo-Json -Compress
}finally{$client.Dispose();if(-not$hostProcess.HasExited){$hostProcess.Kill()};$hostProcess.Dispose()}
