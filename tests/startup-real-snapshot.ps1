param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$exe=(Resolve-Path -LiteralPath $Executable).Path
$root=Join-Path $env:TEMP ('real-snapshot-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root|Out-Null
$scope='real-snapshot-'+[guid]::NewGuid().ToString('N')
$p1=$null;$p2=$null;$p3=$null;$hostPid=0
function Wait-Connected([string]$StateFile,[int]$OldPid=0){
  $limit=(Get-Date).AddSeconds(35)
  do {
    Start-Sleep -Milliseconds 100
    try{$value=Get-Content -LiteralPath $StateFile -Raw|ConvertFrom-Json}catch{$value=$null}
    if($value-and$value.state-eq'connected'-and[int]$value.uiPid-ne$OldPid){return $value}
  } while((Get-Date)-lt$limit)
  throw 'UI did not reach connected state'
}
try {
  $env:CLAUDE_GUI_WORKSPACE=$root
  $env:CLAUDE_GUI_ROOT=$root
  $env:CLAUDE_GUI_TEST_MODE='1'
  $env:CLAUDE_GUI_MUTEX_SCOPE=$scope
  $state=Join-Path $root '.claude-gui-v2\ui-connection-state.json'
  $p1=Start-Process -FilePath $exe -ArgumentList '--ui' -WorkingDirectory $root -WindowStyle Hidden -PassThru
  $s1=Wait-Connected $state
  $hostPid=[int]$s1.hostPid
  $snap=Join-Path $root '.claude-gui-v2\ui-startup-snapshot.png'
  Start-Sleep -Milliseconds 800
  if(Test-Path -LiteralPath $snap){throw 'Private UI snapshot was unexpectedly persisted'}
  Stop-Process -Id ([int]$s1.uiPid) -Force
  Start-Sleep -Milliseconds 500
  [IO.File]::WriteAllText($snap,'synthetic-sensitive-old-frame')
  $p2=Start-Process -FilePath $exe -ArgumentList '--ui' -WorkingDirectory $root -WindowStyle Hidden -PassThru
  $s2=Wait-Connected $state ([int]$s1.uiPid)
  if($s2.startupSnapshotLoaded-eq$true){throw 'Private startup snapshot was replayed'}
  if(Test-Path -LiteralPath $snap){throw 'Obsolete private startup snapshot was not removed'}
  [pscustomobject]@{startupSnapshotPrivacy='PASS';privateFramePersisted=$false;firstUiPid=$s1.uiPid;secondUiPid=$s2.uiPid;secondLaunchLoadedSnapshot=$s2.startupSnapshotLoaded;hostPid=$s2.hostPid}|ConvertTo-Json
} finally {
  foreach($id in @($p1.Id,$p2.Id,$p3.Id,$hostPid)|Where-Object{$_}){Stop-Process -Id $id -Force -ErrorAction SilentlyContinue}
  $resolved=[IO.Path]::GetFullPath($root)
  if($resolved.StartsWith([IO.Path]::GetFullPath($env:TEMP),[StringComparison]::OrdinalIgnoreCase)-and [IO.Path]::GetFileName($resolved).StartsWith('real-snapshot-')){Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue}
  Remove-Item Env:CLAUDE_GUI_WORKSPACE,Env:CLAUDE_GUI_ROOT,Env:CLAUDE_GUI_TEST_MODE,Env:CLAUDE_GUI_MUTEX_SCOPE -ErrorAction SilentlyContinue
}
