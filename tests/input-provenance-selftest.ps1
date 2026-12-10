param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP ('input-provenance-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$env:CLAUDE_GUI_WORKSPACE=$root;$env:CLAUDE_GUI_ROOT=$root
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable))
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$assembly.GetType('ClaudeCodeWorkbench.Bootstrap').GetMethod('InstallAssemblyResolver',$flags).Invoke($null,@())|Out-Null
$assembly.GetType('ClaudeCodeWorkbench.AppPaths').GetMethod('Initialize',$flags).Invoke($null,@())|Out-Null
$runs=Join-Path $root '.claude-gui-v2/runs';[IO.Directory]::CreateDirectory((Join-Path $runs 'origin-run'))|Out-Null
$sid=[guid]::NewGuid().ToString()
$original='请检查工作区，不要修改文件。'
$submitted=$original+"`n`n<workbench_matched_skills>`n以下为已启用、按本轮请求命中的本地 Skill。测试注入`nskill body`n</workbench_matched_skills>"
@{sessionId=$sid;prompt=$submitted;matchedSkills=@(@{active=$true})}|ConvertTo-Json -Depth 5|Set-Content (Join-Path $runs 'origin-run/request.json') -Encoding utf8
$store=[Activator]::CreateInstance($assembly.GetType('ClaudeCodeWorkbench.AgentEventStore'),$true)
$store.GetType().GetMethod('InitializeAndMigrate').Invoke($store,@())|Out-Null
$contextArgs=[object[]]::new(6);$contextArgs[0]='origin-run';$contextArgs[1]='fixture-task';$contextArgs[2]='skill-adapter';$contextArgs[3]='verified skill suffix';$contextArgs[4]=$submitted.Substring($original.Length);$contextArgs[5]=[Newtonsoft.Json.Linq.JObject]::new()
$store.GetType().GetMethod('RecordContext').Invoke($store,$contextArgs)|Out-Null
$literal='用户主动讨论 <workbench_matched_skills>，这不是隐藏注入。'
$entries=@(
 @{type='user';uuid='real-user';message=@{role='user';content=@(@{type='text';text=$submitted})}},
 @{type='user';uuid='literal-user';message=@{role='user';content=@(@{type='text';text=$literal})}},
 @{type='user';uuid='tool-user';tool_use_result=@{ok=$true};message=@{role='user';content=@(@{type='tool_result';tool_use_id='read-one';content='tool output'},@{type='text';text='工具附带的摘要'})}}
)
$file=Join-Path $root "$sid.jsonl";$entries|ForEach-Object{$_|ConvertTo-Json -Depth 12 -Compress}|Set-Content $file -Encoding utf8
$parse=$assembly.GetType('ClaudeCodeWorkbench.WorkbenchApi').GetMethod('ParseTranscript',$flags)
$arguments=[object[]]::new(2);$arguments[0]=[string]$file;$arguments[1]=$true;$result=$parse.Invoke($null,$arguments)
$rows=$result['messages'];if([string]$rows[0]['text']-ne$original){throw 'Exact recorded legacy injection was not restored'}
if([string]$rows[1]['text']-ne$literal-or[string]$rows[1]['role']-ne'user'){throw 'Literal user text was changed heuristically'}
if([string]$rows[2]['role']-ne'system'-or[string]$rows[2]['sourceKind']-ne'core-internal'){throw 'Snake-case tool result was presented as human input'}
# A different core session must not inherit another session's provenance map.
$arguments[0]=[string](Join-Path $root (([guid]::NewGuid().ToString())+'.jsonl'));Copy-Item -LiteralPath $file -Destination $arguments[0]
$foreign=$parse.Invoke($null,$arguments);if([string]$foreign['messages'][0]['text']-ne$submitted){throw 'Input provenance crossed session boundaries'}
$worker=$assembly.GetType('ClaudeCodeWorkbench.NativeWorkerHandle').GetMethod('BlocksAutomaticContinuation',$flags)
foreach($json in @('{"type":"user","isMeta":true,"message":"status string"}','{"type":"stream_event","event":{"type":"message_delta","delta":null}}','{"type":"stream_event","event":{"type":"content_block_start","content_block":"unknown"}}')){
 $args=[object[]]::new(1);$args[0]=[Newtonsoft.Json.Linq.JObject]::Parse($json);if($worker.Invoke($null,$args)){throw 'Non-terminal worker shape was incorrectly stopped'}
}
$args[0]=[Newtonsoft.Json.Linq.JObject]::Parse('{"type":"stream_event","event":{"type":"message_delta","delta":{"stop_reason":"max_tokens"}}}')
if(-not$worker.Invoke($null,$args)){throw 'Output-limit safety boundary was removed'}
$jobType=$assembly.GetType('ClaudeCodeWorkbench.ApiServer+Job')
$job=[Activator]::CreateInstance($jobType,$true)
$dateFile=[string](Join-Path $root 'terminal-date.json')
$jobType.GetField('StatusPath').SetValue($job,$dateFile)
$terminal=$assembly.GetType('ClaudeCodeWorkbench.ApiServer').GetMethod('TerminalAt',$flags)
$cultureBefore=[Threading.Thread]::CurrentThread.CurrentCulture
try {
 foreach($culture in @('en-SG','en-US','zh-CN','de-DE')){
  [Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]::GetCultureInfo($culture)
  foreach($iso in @('2026-11-02T18:07:10+08:00','2026-02-11T18:07:10+08:00','2026-03-08T01:59:59-08:00')){
   [IO.File]::WriteAllText($dateFile,'{"finishedAt":"'+$iso+'"}')
   $dateArgs=[object[]]::new(1);$dateArgs[0]=$job;$actual=$terminal.Invoke($null,$dateArgs)
   $expected=[DateTimeOffset]::Parse($iso,[Globalization.CultureInfo]::InvariantCulture)
   if($actual.ToUniversalTime().Ticks-ne$expected.ToUniversalTime().Ticks){throw "Terminal date changed by locale: $culture $iso"}
  }
 }
}finally{[Threading.Thread]::CurrentThread.CurrentCulture=$cultureBefore}
Write-Output 'PASS terminal timestamps across four locales and ambiguous month/day dates'
Write-Output 'PASS exact provenance, literal markers, session isolation, snake-case tool results, variant JSON shapes and retained output-limit boundary'
Remove-Item Env:CLAUDE_GUI_WORKSPACE,Env:CLAUDE_GUI_ROOT -ErrorAction SilentlyContinue
