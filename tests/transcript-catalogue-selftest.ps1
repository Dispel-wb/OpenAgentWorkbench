param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable))
$sf=[Reflection.BindingFlags]'Static,NonPublic';$if=[Reflection.BindingFlags]'Instance,NonPublic'
$paths=$a.GetType('ClaudeCodeWorkbench.AppPaths',$true)
$root=Join-Path ([IO.Path]::GetTempPath()) ('catalogue-test-'+[guid]::NewGuid().ToString('N'))
$data=Join-Path $root '.claude-gui-v2';$messages=Join-Path $data 'messages'
[IO.Directory]::CreateDirectory($messages)|Out-Null
foreach($pair in @(@('Workspace',$root),@('Data',$data),@('Messages',$messages))){$paths.GetField(('<'+$pair[0]+'>k__BackingField'),$sf).SetValue($null,$pair[1])}
$t=$a.GetType('ClaudeCodeWorkbench.WorkbenchApi',$true)
$api=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($t)
$list=$t.GetMethod('ListTranscripts',$if);$find=$t.GetMethod('FindTranscript',$if)
$fixture=Join-Path ([Environment]::GetFolderPath('UserProfile')) ('.claude/projects/catalogue-regression-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($fixture)|Out-Null
$live=[guid]::NewGuid().ToString();$old=[guid]::NewGuid().ToString();$arch=[guid]::NewGuid().ToString();$deleted=[guid]::NewGuid().ToString()
try {
 foreach($id in @($live,$old,$arch,$deleted)){
  $line=@{type='user';sessionId=$id;cwd=$root;timestamp='2026-10-22T00:00:00Z';message=@{role='user';content='synthetic catalogue fixture'}}|ConvertTo-Json -Depth 6 -Compress
  [IO.File]::WriteAllText((Join-Path $fixture ($id+'.jsonl')),$line)
 }
 $sessions=@(@{id='gui-live';claudeSessionId=$live;workspace=$root},@{id='gui-archive';claudeSessionId=$arch;workspace=$root;archived=$true},@{id='gui-deleted';claudeSessionId=$deleted;workspace=$root})|ConvertTo-Json
 [IO.File]::WriteAllText((Join-Path $data 'sessions.json'),$sessions)
 [IO.File]::WriteAllText((Join-Path $data 'deleted-sessions.json'),(@($deleted)|ConvertTo-Json -AsArray))
 $found=$list.Invoke($api,[object[]]@('',''))
 if($found.Count-ne1-or[string]$found[0]['id']-ne$live){throw 'Global search exposes unregistered archived or deleted native history'}
 foreach($id in @($old,$deleted)){if($null-ne$find.Invoke($api,[object[]]@($id,'',$true))){throw 'Direct transcript read bypassed catalogue'}}
 if($null-ne$find.Invoke($api,[object[]]@($arch,'',$false))){throw 'Archive leaked'}
 if($null-eq$find.Invoke($api,[object[]]@($arch,'',$true))){throw 'Explicit archive preview broken'}
 if($null-eq$find.Invoke($api,[object[]]@($live,'',$false))){throw 'Live session cannot open'}
 [IO.File]::WriteAllText((Join-Path $data 'projects-hidden.json'),(@($root)|ConvertTo-Json -AsArray))
 if($list.Invoke($api,[object[]]@('','')).Count-ne0){throw 'Removed project leaked into search'}
 if($null-ne$find.Invoke($api,[object[]]@($live,'',$false))){throw 'Removed project directly reopened'}
 'PASS native search: registered-only, legacy no-tombstone, foreign histories, archive preview, deleted direct-read, removed-project guards'
} finally {
 # Only the unique synthetic directories created above are removed.
 if((Split-Path $fixture -Leaf)-like'catalogue-regression-*'){Remove-Item -LiteralPath $fixture -Recurse -Force}
 if((Split-Path $root -Leaf)-like'catalogue-test-*'){Remove-Item -LiteralPath $root -Recurse -Force}
}
