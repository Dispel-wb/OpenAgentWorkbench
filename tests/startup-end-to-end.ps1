param([Parameter(Mandatory=$true)][string]$Executable,[int]$Runs=3)
$ErrorActionPreference='Stop';$exe=[IO.Path]::GetFullPath($Executable);$results=@()
Add-Type -Path (Join-Path $PSScriptRoot 'window-visibility-fixture.cs')
for($run=0;$run-lt$Runs;$run++){
 $root=Join-Path ([IO.Path]::GetTempPath()) ('startup-e2e-'+[guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory($root)|Out-Null
 $start=[Diagnostics.ProcessStartInfo]::new($exe);$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.WindowStyle='Hidden';$start.WorkingDirectory=$root;$start.Environment['CLAUDE_GUI_WORKSPACE']=$root;$start.Environment['CLAUDE_GUI_ROOT']=$root;$start.Environment['CLAUDE_GUI_TEST_MODE']='1';$start.Environment['CLAUDE_GUI_MUTEX_SCOPE']='startup-e2e-'+[guid]::NewGuid().ToString('N')
 $timer=[Diagnostics.Stopwatch]::StartNew();$ui=[Diagnostics.Process]::Start($start);$hostProcess=$null;$firstVisible=$null
 try{
  $deadline=(Get-Date).AddSeconds(45);$state=$null
  do{
   Start-Sleep -Milliseconds 80
   $handle=[VisibleWindowFixture]::Find([uint32]$ui.Id)
   if($null-eq$firstVisible-and$handle-ne[IntPtr]::Zero-and[VisibleWindowFixture]::IsWindowVisible($handle)){$firstVisible=$timer.ElapsedMilliseconds}
   try{$state=Get-Content (Join-Path $root '.claude-gui-v2/ui-connection-state.json') -Raw|ConvertFrom-Json}catch{}
  }while(($null-eq$state-or$state.state-ne'connected')-and(Get-Date)-lt$deadline)
  if($state.state-ne'connected'){throw 'Fresh UI+Host failed to become ready'}
  if($null-eq$firstVisible){throw 'Connected UI never became visible'}
  $runtime=Get-Content (Join-Path $root '.claude-gui-v2/runtime-state.json') -Raw|ConvertFrom-Json
  $hostProcess=[Diagnostics.Process]::GetProcessById([int]$runtime.pid)
  if([IO.Path]::GetFullPath($hostProcess.MainModule.FileName)-ne$exe){throw 'Fixture Host identity mismatch'}
  $results+=@{run=$run+1;firstVisibleMs=$firstVisible;fullyReadyMs=$timer.ElapsedMilliseconds;stages=$state.startupTimingsMs}
 }finally{
  if($null-eq$hostProcess){try{$runtime=Get-Content (Join-Path $root '.claude-gui-v2/runtime-state.json') -Raw|ConvertFrom-Json;$p=[Diagnostics.Process]::GetProcessById([int]$runtime.pid);if([IO.Path]::GetFullPath($p.MainModule.FileName)-eq$exe){$hostProcess=$p}}catch{}}
  foreach($owned in @($ui,$hostProcess)){if($null-ne$owned-and-not$owned.HasExited){$owned.Kill()}}
 }
}
@{state='passed';candidateSha256=(Get-FileHash $exe).Hash;method='Stopwatch before Process.Start: fresh Host, UI and WebView2 profile; empty isolated data, not the user dataset or clean OS';runs=$results}|ConvertTo-Json -Depth 8
