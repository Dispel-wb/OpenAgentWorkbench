param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$f=[Reflection.BindingFlags]'Static,NonPublic'
$m=$a.GetType('ClaudeCodeWorkbench.WorkbenchApi').GetMethod('ParseTranscript',$f)
$file=Join-Path ([IO.Path]::GetTempPath()) ('role-fixture-'+[guid]::NewGuid().ToString('N')+'.jsonl')
$rows=@(
 @{type='user';uuid='real-user';message=@{role='user';content='Output token limit hit. (real typed text)'}},
 @{type='user';uuid='meta';isMeta=$true;message=@{role='user';content='Output token limit hit. Resume directly'}},
 @{type='user';uuid='compact';isCompactSummary=$true;message=@{role='user';content='Synthetic summary'}},
 @{type='user';uuid='synthetic';isSynthetic=$true;message=@{role='user';content='Synthetic internal instruction'}},
 @{type='user';uuid='assistant';message=@{id='assistant-content';role='assistant';content='Assistant output'}},
 @{type='user';uuid='tool';toolUseResult=@{};message=@{role='user';content=@(@{type='tool_result';content='Tool output'})}}
)
[IO.File]::WriteAllLines($file,[string[]]@($rows|ForEach-Object{$_|ConvertTo-Json -Depth 8 -Compress}))
try{
 $result=$m.Invoke($null,[object[]]@([string]$file,$true));$messages=@($result['messages'])
 if(@($messages|Where-Object{[string]$_['role']-eq'user'}).Count-ne1){throw 'Internal records masquerade as user input'}
 if(@($messages|Where-Object{[string]$_['role']-eq'system'}).Count-ne3){throw 'Internal source markers ignored'}
 if(@($messages|Where-Object{[string]$_['role']-eq'assistant'}).Count-ne1){throw 'Assistant body role lost'}
 if([string]$result['title']-ne'Output token limit hit. (real typed text)'){throw 'Actual user text was reclassified by wording'}
 'PASS real user, meta, compact summary, synthetic, assistant role, tool results'
}finally{Remove-Item -LiteralPath $file -Force}
