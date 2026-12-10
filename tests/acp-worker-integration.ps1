param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('workbench-acp-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$dep=&(Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1')
$fake=Join-Path $root 'fake-acp.exe'
&$dep.Compiler /nologo /target:exe /platform:x64 "/out:$fake" "/reference:$($dep.Json)" (Join-Path $PSScriptRoot 'fake-acp-worker.cs')
if($LASTEXITCODE-ne0){throw 'ACP fixture compilation failed'}
Copy-Item -LiteralPath $dep.Json -Destination (Join-Path $root 'Newtonsoft.Json.dll')
function Run-Bridge([string]$Id,[string]$Mode,[string]$Scenario,[bool]$Resume=$false){
 $config=Join-Path $root ($Id+'.json')
 @{harness=$Id;transport='acp';executable=$fake;arguments=@('acp');workspace=$root;permissionMode=$Mode;statePath=(Join-Path $root ($Id+'-state.json'));resume=$Resume}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $config -Encoding utf8
 $start=[Diagnostics.ProcessStartInfo]::new([IO.Path]::GetFullPath($Executable),'--agent-worker-bridge "'+$config+'"')
 $start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardInput=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
 $start.StandardOutputEncoding=[Text.UTF8Encoding]::new($false);$start.Environment['WORKBENCH_ACP_SCENARIO']=$Scenario
 $process=[Diagnostics.Process]::Start($start)
 try{
  $output=$process.StandardOutput.ReadToEndAsync();$errors=$process.StandardError.ReadToEndAsync()
  $process.StandardInput.WriteLine('{"type":"user","message":{"content":[{"type":"text","text":"test"}]}}');$process.StandardInput.Close()
  if(-not$process.WaitForExit(20000)){$process.Kill();throw 'ACP bridge test timeout'}
  @{Code=$process.ExitCode;Text=$output.Result;Errors=$errors.Result}
 }finally{$process.Dispose()}
}
foreach($id in @('gemini','qwen','opencode','kimi','grok','trae')){
 $result=Run-Bridge $id 'agent' '';if($result.Code-ne0-or-not$result.Text.Contains('ACP 中文结果')){throw("ACP $id failed: "+$result.Text+$result.Errors)}
 $resume=Run-Bridge $id 'full' '' $true;if($resume.Code-ne0){throw("ACP resume $id failed: "+$resume.Text)}
}
foreach($mode in @('readonly','plan','edit','scoped','manual')){$result=Run-Bridge 'gemini' $mode '';if($result.Code-eq0){throw("Restricted mode $mode ran without enforcement")}}
foreach($scenario in @('version-mismatch','cross-session')){$result=Run-Bridge 'gemini' 'full' $scenario;if($result.Code-eq0){throw("Unsafe ACP scenario $scenario was accepted")}}
$setupPermission=Run-Bridge 'gemini' 'full' 'setup-permission';if($setupPermission.Code-ne0){throw('Setup permission was not denied safely: '+$setupPermission.Text)}
$setupTimeout=Run-Bridge 'gemini' 'full' 'setup-timeout';if($setupTimeout.Code-eq0-or-not$setupTimeout.Text.Contains('超时')){throw('Setup timeout was not enforced: '+$setupTimeout.Text)}
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$catalog=$assembly.GetType('ClaudeCodeWorkbench.AcpWorkerCatalog',$true)
$paths=$assembly.GetType('ClaudeCodeWorkbench.AppPaths',$true);$paths.GetProperty('Workspace').SetValue($null,$root)
$oldProbeScenario=$env:WORKBENCH_ACP_SCENARIO;$env:WORKBENCH_ACP_SCENARIO='probe-flood';$boundedRejected=$false
try{$null=$catalog.GetMethod('Probe',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,[object[]]@([string]$fake,[object][string[]]@('--help')))}
catch{if($_.Exception.InnerException.Message-notmatch'输出过长|output|Output'){throw};$boundedRejected=$true}
finally{$env:WORKBENCH_ACP_SCENARIO=$oldProbeScenario}
if(-not$boundedRejected){throw 'Unbounded help flood was accepted'}
$start=[Diagnostics.ProcessStartInfo]::new([IO.Path]::GetFullPath($Executable),'--host')
$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.WorkingDirectory=$root
$start.Environment['CLAUDE_GUI_WORKSPACE']=$root;$start.Environment['CLAUDE_GUI_TEST_MODE']='1';$start.Environment['CLAUDE_GUI_MUTEX_SCOPE']='acp-'+[guid]::NewGuid().ToString('N')
foreach($id in @('gemini','qwen','opencode','kimi','grok','trae')){$start.Environment['WORKBENCH_'+$id.ToUpperInvariant()+'_EXE']=$fake}
$hostProcess=[Diagnostics.Process]::Start($start)
function Wait-Result([scriptblock]$Action,[scriptblock]$Condition){$end=(Get-Date).AddSeconds(25);do{Start-Sleep -Milliseconds 80;try{$v=&$Action;if(&$Condition $v){return $v}}catch{}}while((Get-Date)-lt$end);throw 'ACP API wait timed out'}
try{
 $runtime=Wait-Result {Get-Content -LiteralPath (Join-Path $root '.claude-gui-v2/runtime-state.json') -Raw|ConvertFrom-Json} {param($v)$v.state-eq'running'}
 Add-Type -AssemblyName System.Security
 $secret=[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($runtime.authProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
 $base="http://127.0.0.1:$($runtime.port)";$headers=@{'X-Desktop-Secret'=$secret;'X-Workbench-Protocol'='2'}
 foreach($id in @('gemini','qwen','opencode','kimi','grok','trae')){
  $session=[guid]::NewGuid().ToString()
  $body=@{workspace=$root;prompt='native-account';workerHarness=$id;permissionMode='agent';sessionId=$session;claudeSessionId=$session;resume=$false;attachments=@();allowedDirs=@();allowedTools=@();disallowedTools=@()}
  $run=Invoke-RestMethod -Uri ($base+'/api/chat/start') -Headers $headers -Method POST -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes(($body|ConvertTo-Json -Compress)))
  $poll=Wait-Result {Invoke-RestMethod -Uri ($base+"/api/chat/poll/$($run.jobId)?after=0") -Headers $headers} {param($v)$v.status.state-eq'completed'-or$v.status.state-eq'failed'}
  if($poll.status.state-ne'completed'-or$poll.status.providerHealthSkipped-ne'native_cli_account'){throw("$id native-account API failed: "+($poll|ConvertTo-Json -Depth 10 -Compress))}
 }
}finally{if($runtime.pid){Stop-Process -Id ([int]$runtime.pid) -Force -ErrorAction SilentlyContinue};if(-not$hostProcess.HasExited){$hostProcess.Kill()};$hostProcess.Dispose()}
[pscustomobject]@{Families=6;NativeAuth='explicit';NoProviderTokenApi='PASS';FakeProtocolRegression='PASS';PermissionAllowOnce='PASS';SetupPermissionDenied='PASS';SetupTimeout='PASS';BoundedProbe='PASS';RestrictedModesFailClosed='PASS';Resume='PASS';VersionMismatch='PASS';CrossSessionRejected='PASS';RealInstalledCliTested=$false;Workspace=$root}|Format-List
