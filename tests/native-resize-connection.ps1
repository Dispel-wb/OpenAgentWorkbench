param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public static class PreviewResizeFixture{[DllImport("user32.dll")] static extern bool EnumWindows(Callback c,IntPtr p);delegate bool Callback(IntPtr w,IntPtr p);[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint p);public static IntPtr Find(uint pid){IntPtr found=IntPtr.Zero;EnumWindows((w,p)=>{uint owner;GetWindowThreadProcessId(w,out owner);if(owner==pid){found=w;return false;}return true;},IntPtr.Zero);return found;}[DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window,int mode);}'
$root=Join-Path ([IO.Path]::GetTempPath()) ('preview-resize-'+[guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory($root)|Out-Null
$hostProcess=$null;$uiProcess=$null;$scope='preview-resize-'+[guid]::NewGuid().ToString('N')
function Start-Owned($mode){$p=[Diagnostics.ProcessStartInfo]::new([IO.Path]::GetFullPath($Executable),$mode);$p.UseShellExecute=$false;$p.CreateNoWindow=$true;$p.WindowStyle='Hidden';$p.WorkingDirectory=$root;$p.Environment['CLAUDE_GUI_WORKSPACE']=$root;$p.Environment['CLAUDE_GUI_ROOT']=$root;$p.Environment['CLAUDE_GUI_TEST_MODE']='1';$p.Environment['CLAUDE_GUI_MUTEX_SCOPE']=$scope;[Diagnostics.Process]::Start($p)}
try {
 $hostProcess=Start-Owned '--host';Start-Sleep -Seconds 2;$uiProcess=Start-Owned '--ui'
 $statePath=Join-Path $root '.claude-gui-v2/ui-connection-state.json';$deadline=(Get-Date).AddSeconds(40)
 do{Start-Sleep -Milliseconds 250;$state=$null;try{$state=Get-Content $statePath -Raw|ConvertFrom-Json}catch{}}while($state.state-ne'connected'-and(Get-Date)-lt$deadline)
 if($state.state-ne'connected'){throw 'Test UI did not connect'}
 $uiProcess.Refresh();$handle=[PreviewResizeFixture]::Find([uint32]$uiProcess.Id);if($handle-eq[IntPtr]::Zero){throw 'No owned test UI window'}
 foreach($mode in @(3,6,9,3,6,9,3,6,9)){
  [PreviewResizeFixture]::ShowWindowAsync($handle,$mode)|Out-Null;Start-Sleep -Milliseconds 1200
  $state=Get-Content $statePath -Raw|ConvertFrom-Json
  if($state.state-ne'connected'){throw "Resize mode $mode lost Host connection"}
 }
 if($hostProcess.HasExited-or$uiProcess.HasExited){throw 'Owned Host/UI exited during resize'}
 'PASS three maximize/minimize/restore cycles; owned Host and UI remain connected'
} finally {
 foreach($owned in @($uiProcess,$hostProcess)){if($null-ne$owned-and-not$owned.HasExited){$owned.Kill()}}
}
