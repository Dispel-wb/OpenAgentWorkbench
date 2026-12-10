param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP ('dsh-alignment-'+[guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory($root)|Out-Null
$env:CLAUDE_GUI_WORKSPACE=$root;$env:CLAUDE_GUI_ROOT=$root
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$assembly.GetType('ClaudeCodeWorkbench.Bootstrap').GetMethod('InstallAssemblyResolver',$flags).Invoke($null,@())|Out-Null
$assembly.GetType('ClaudeCodeWorkbench.AppPaths').GetMethod('Initialize',$flags).Invoke($null,@())|Out-Null
$relay=$assembly.GetType('ClaudeCodeWorkbench.DeepSeekReasoningRelay')
$input=[Newtonsoft.Json.Linq.JObject]::Parse('{"max_tokens":32000,"thinking":{"type":"enabled","budget_tokens":12000},"output_config":{"effort":"max","other":"preserve"},"messages":[{"role":"assistant","content":[{"type":"thinking","thinking":"signed thought","signature":"signature"},{"type":"tool_use","id":"t","name":"Read","input":{"file_path":"x"}}]}]}')
$original=$input.ToString();$cases=0
foreach($effort in @('off','low','high','max')){
 $output=$relay.GetMethod('Prepare',$flags).Invoke($null,@($input,$effort))
 if([string]$output['thinking']['type']-ne$(if($effort-eq'off'){'disabled'}else{'enabled'})){throw 'Thinking type mapping failed'}
 if($output['thinking']['budget_tokens']){throw 'Unsupported budget_tokens survived'}
 if($effort-eq'off'){if($output['output_config']['effort']){throw 'Off retained effort'}}elseif([string]$output['output_config']['effort']-ne$effort){throw 'Effort mapping failed'}
 if($output['messages'].ToString()-ne$input['messages'].ToString()-or[int]$output['max_tokens']-ne32000-or[string]$output['output_config']['other']-ne'preserve'){throw 'History/output limit modified'}
 $cases++
}
if($input.ToString()-ne$original){throw 'Caller request mutated'}
try{$relay.GetMethod('Prepare',$flags).Invoke($null,@($input,'medium'));throw 'Unsupported effort accepted'}catch {if($_.Exception.ToString()-notmatch 'ArgumentException'){throw}}
$catalog=$assembly.GetType('ClaudeCodeWorkbench.SkillCatalogSelfTest').GetMethod('Run',$flags).Invoke($null,@([string]$root));if($catalog-ne0){throw "Skill trust/catalog selftest failed $catalog"}
$skill=$assembly.GetType('ClaudeCodeWorkbench.SkillCatalog');$built=$skill.GetMethod('Build',$flags).Invoke($null,@([string]$root,'用户要求 HTML SVG CSS 设计和语音，不曾点名 skill','claude'))
if($built['matched'].Count-ne0){throw 'Generic format words triggered full skills'}
$parse=$assembly.GetType('ClaudeCodeWorkbench.WorkbenchApi').GetMethod('ParseTranscript',$flags);$transcript=Join-Path $root (([guid]::NewGuid().ToString())+'.jsonl')
$thought='思考保留'+('x'*14000)
@{type='assistant';uuid='entry';message=@{id='msg';role='assistant';content=@(@{type='thinking';thinking=$thought},@{type='text';text='最终结果'});stop_reason='end_turn'}}|ConvertTo-Json -Compress -Depth 8|Set-Content $transcript -Encoding utf8
$parsed=$parse.Invoke($null,@([string]$transcript,$true));$row=$parsed['messages'][0];$flow=$row['workflow'][0]
if([string]$row['text']-ne'最终结果'-or[string]$flow['kind']-ne'reasoning'-or[string]$flow['detail']-ne$thought-or[string]$flow['id']-ne'msg:reasoning:0'){throw 'Transcript thinking separation failed'}
@{state='passed';wireMappings=$cases;historyAndLimitsPreserved=$true;invalidEffortRejected=$true;skillTrustPreserved=$true;formatKeywordsNotSkillInvocation=$true;longTranscriptReasoningRetained=$true;candidateSha256=(Get-FileHash $Executable).Hash}|ConvertTo-Json
