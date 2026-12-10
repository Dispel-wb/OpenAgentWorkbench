param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
if(-not('VisibleWindowFixture' -as [type])){Add-Type -Path (Join-Path $PSScriptRoot 'window-visibility-fixture.cs')}
$root=Join-Path ([IO.Path]::GetTempPath()) ('preview-resize-'+[guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory($root)|Out-Null
$hostProcess=$null;$uiProcess=$null;$scope='preview-resize-'+[guid]::NewGuid().ToString('N')
function Start-Owned($mode){$p=[Diagnostics.ProcessStartInfo]::new([IO.Path]::GetFullPath($Executable),$mode);$p.UseShellExecute=$false;$p.CreateNoWindow=$true;$p.WindowStyle='Hidden';$p.WorkingDirectory=$root;$p.Environment['CLAUDE_GUI_WORKSPACE']=$root;$p.Environment['CLAUDE_GUI_ROOT']=$root;$p.Environment['CLAUDE_GUI_TEST_MODE']='1';$p.Environment['CLAUDE_GUI_MUTEX_SCOPE']=$scope;[Diagnostics.Process]::Start($p)}
try {
 $hostProcess=Start-Owned '--host';Start-Sleep -Seconds 2;$uiProcess=Start-Owned '--ui'
 $statePath=Join-Path $root '.claude-gui-v2/ui-connection-state.json';$deadline=(Get-Date).AddSeconds(40)
 do{Start-Sleep -Milliseconds 250;$state=$null;try{$state=Get-Content $statePath -Raw|ConvertFrom-Json}catch{}}while($state.state-ne'connected'-and(Get-Date)-lt$deadline)
 if($state.state-ne'connected'){throw 'Test UI did not connect'}
 $uiProcess.Refresh();$handle=[VisibleWindowFixture]::Find([uint32]$uiProcess.Id);if($handle-eq[IntPtr]::Zero){throw 'No owned test UI window'}
 Start-Sleep -Milliseconds 700
 if(-not[VisibleWindowFixture]::IsWindowVisible($handle)){throw 'Connected UI is not actually visible after hidden-process startup'}
 [VisibleWindowFixture]::ShowWindowAsync($handle,0)|Out-Null;Start-Sleep -Milliseconds 200
 if([VisibleWindowFixture]::IsWindowVisible($handle)){throw 'Fixture did not hide window'}
 $duplicate=Start-Owned '--ui';$duplicate.WaitForExit(10000)|Out-Null;Start-Sleep -Milliseconds 500
 if(-not[VisibleWindowFixture]::IsWindowVisible($handle)-or[VisibleWindowFixture]::IsIconic($handle)){throw 'Repeated launch did not restore actual UI visibility'}
 foreach($mode in @(3,6,9,3,6,9,3,6,9)){
  [VisibleWindowFixture]::ShowWindowAsync($handle,$mode)|Out-Null;Start-Sleep -Milliseconds 1200
  $state=Get-Content $statePath -Raw|ConvertFrom-Json
  if($state.state-ne'connected'){throw "Resize mode $mode lost Host connection"}
 }
 if($hostProcess.HasExited-or$uiProcess.HasExited){throw 'Owned Host/UI exited during resize'}
 if(-not[VisibleWindowFixture]::IsWindowVisible($handle)-or[VisibleWindowFixture]::IsIconic($handle)){throw 'Final actual window hidden'}
 'PASS named UI visible after hidden-process startup; repeated launch restores hidden UI; three resize cycles'
} finally {
 foreach($owned in @($uiProcess,$hostProcess)){if($null-ne$owned-and-not$owned.HasExited){$owned.Kill()}}
}
