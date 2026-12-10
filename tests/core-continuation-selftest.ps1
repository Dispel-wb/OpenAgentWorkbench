param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop';$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$m=$a.GetType('ClaudeCodeWorkbench.NativeWorkerHandle').GetMethod('BlocksAutomaticContinuation',[Reflection.BindingFlags]'Static,NonPublic')
$cases=@(
 @('{"type":"stream_event","event":{"type":"message_delta","delta":{"stop_reason":"max_tokens"}}}',$true),
 @('{"type":"stream_event","event":{"type":"message_delta","delta":{"stop_reason":"tool_use"}}}',$false),
 @('{"type":"stream_event","parent_tool_use_id":"child","event":{"type":"message_delta","delta":{"stop_reason":"max_tokens"}}}',$false),
 @('{"type":"user","message":{"content":"Output token limit hit. Resume directly"}}',$false),
 @('{"type":"user","isMeta":true,"message":{"content":"Output token limit hit. Resume directly"}}',$true),
 @('{"type":"user","isCompactSummary":true,"message":{"content":"Summary"}}',$false))
foreach($case in $cases){$v=[Newtonsoft.Json.Linq.JObject]::Parse($case[0]);if([bool]$m.Invoke($null,[object[]]@(,$v))-ne$case[1]){throw 'Automatic continuation policy mismatch'}}
'PASS output-limit stop; internal retry stop; genuine user, tool and subagent boundaries preserved'
