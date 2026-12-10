param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop';$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$m=$a.GetType('ClaudeCodeWorkbench.WorkbenchApi').GetMethod('ParseTranscript',[Reflection.BindingFlags]'Static,NonPublic')
$count=0
foreach($seed in @(17,41,73,101,149)){
 $file=Join-Path ([IO.Path]::GetTempPath()) ('output-provenance-'+[guid]::NewGuid().ToString('N')+'.jsonl')
 $rows=@(
 @{type='user';uuid="u-$seed";message=@{role='user';content="question-$seed"}},
 @{type='assistant';uuid="p-$seed";message=@{id='repeated-core-id';role='assistant';stop_reason='tool_use';content=@(@{type='text';text='Preparing file'},@{type='tool_use';id="tool-$seed";name='Write';input=@{path='answer.svg'}})}},
 @{type='user';uuid="meta-$seed";isMeta=$true;message=@{role='user';content='Core-only note'}},
 @{type='assistant';uuid="f-$seed";message=@{id="final-$seed";role='assistant';stop_reason='end_turn';content=@(@{type='text';text="Final answer $seed"})}},
 @{type='user';uuid="next-$seed";message=@{role='user';content='next question'}},
 @{type='assistant';uuid="cut-$seed";message=@{id='repeated-core-id';role='assistant';stop_reason='max_tokens';content=@(@{type='text';text='unfinished answer'})}}
 )
 [IO.File]::WriteAllLines($file,[string[]]@($rows|ForEach-Object{$_|ConvertTo-Json -Depth 12 -Compress}))
 try{
  $result=$m.Invoke($null,[object[]]@([string]$file,$true));$messages=@($result['messages']);$assist=@($messages|Where-Object{[string]$_['role']-eq'assistant'})
  if($assist.Count-ne3){throw 'Core message IDs merged across user turns'}
  if([string]$assist[0]['turnId']-ne"u-$seed"-or[bool]$assist[0]['terminalAnswer']-or-not[bool]$assist[0]['hasToolUse']){throw 'Tool progress has wrong final/turn metadata'}
  if([string]$assist[1]['turnId']-ne"u-$seed"-or-not[bool]$assist[1]['terminalAnswer']-or[bool]$assist[1]['hasToolUse']){throw 'Terminal answer metadata wrong'}
  if([string]$assist[2]['turnId']-ne"next-$seed"-or-not[bool]$assist[2]['incomplete']-or[bool]$assist[2]['terminalAnswer']){throw 'Truncated answer promoted to terminal answer'}
  $meta=@($messages|Where-Object{[string]$_['sourceKind']-eq'core-internal'})
  if($meta.Count-ne1-or[string]$meta[0]['role']-ne'system'-or[string]$meta[0]['turnId']-ne"u-$seed"){throw 'Internal message became a new user turn'}
  $count++
 }finally{Remove-Item -LiteralPath $file -Force}
}
"PASS $count native provenance scenarios: turn ownership, internal records, tool progress, terminal answer, truncated output and repeated core IDs"
