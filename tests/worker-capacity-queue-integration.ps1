param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop';$Executable=(Resolve-Path -LiteralPath $Executable).Path
function Wait-Until([scriptblock]$Action,[scriptblock]$Predicate,[int]$Seconds=25){$expires=(Get-Date).AddSeconds($Seconds);do{Start-Sleep -Milliseconds 100;try{$value=&$Action}catch{$value=$null};if(&$Predicate $value){return $value}}while((Get-Date)-lt$expires);throw('Timed out waiting for capacity queue: '+$script:stage)}
function Connect-Host([string]$RuntimePath){$runtime=Wait-Until{try{if(Test-Path -LiteralPath $RuntimePath){Get-Content -LiteralPath $RuntimePath -Raw -Encoding UTF8|ConvertFrom-Json}}catch{$null}}{param($v)$null-ne$v-and$v.state-eq'running'};Add-Type -AssemblyName System.Security;$plain=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([string]$runtime.authProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser);@{Runtime=$runtime;Base="http://127.0.0.1:$($runtime.port)";Headers=@{'X-Desktop-Secret'=[Text.Encoding]::UTF8.GetString($plain);'X-Workbench-Protocol'='2'}}}
function Api($Connection,[string]$Path,[string]$Method='GET',$Body=$null){$args=@{Uri=$Connection.Base+$Path;Headers=$Connection.Headers;Method=$Method};if($null-ne$Body){$args.ContentType='application/json; charset=utf-8';$args.Body=[Text.Encoding]::UTF8.GetBytes(($Body|ConvertTo-Json -Depth 12 -Compress))};Invoke-RestMethod @args}
function Api-Status($Connection,[string]$Path,$Body){
 $bytes=[Text.Encoding]::UTF8.GetBytes(($Body|ConvertTo-Json -Depth 12 -Compress))
 $response=Invoke-WebRequest -UseBasicParsing -SkipHttpErrorCheck -Uri ($Connection.Base+$Path) -Headers $Connection.Headers -Method POST -ContentType 'application/json; charset=utf-8' -Body $bytes
 @{Status=[int]$response.StatusCode;Body=[string]$response.Content}
}

$root=Join-Path ([IO.Path]::GetTempPath()) ('claude-capacity-'+[guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory($root)|Out-Null
$fake=Join-Path $root 'fake-claude.exe';$testDependencies = & (Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1');$csc = $testDependencies.Compiler;$json = $testDependencies.Json
&$csc /nologo /target:exe /platform:x64 "/out:$fake" "/reference:$json" (Join-Path $PSScriptRoot 'fake-claude-worker.cs');if($LASTEXITCODE-ne0){throw'Fake worker build failed'};Copy-Item -LiteralPath $json -Destination (Join-Path $root 'Newtonsoft.Json.dll');Add-Type -LiteralPath $json
$env:CLAUDE_GUI_WORKSPACE=$root;$env:CLAUDE_GUI_ROOT='D:\softwares\ClaudeCode';$env:CLAUDE_GUI_CLAUDE_EXE=$fake;$env:CLAUDE_GUI_TEST_MODE='1';$env:CLAUDE_GUI_MUTEX_SCOPE='capacity-'+[guid]::NewGuid().ToString('N')
$runtimePath=Join-Path $root '.claude-gui-v2\runtime-state.json';$hostProcess=Start-Process -FilePath $Executable -ArgumentList '--host' -WorkingDirectory $root -WindowStyle Hidden -PassThru
try{
 $connection=Connect-Host $runtimePath
 Api $connection '/api/providers' 'POST' @{id='offline-capacity';name='Offline Capacity';token='stub';authStyle='bearer';text=@{enabled=$true;protocol='openai';baseUrl='http://127.0.0.1:9/v1';models=@('offline-model')};image=@{enabled=$false;protocol='openai-images';baseUrl='';models=@()}}|Out-Null
 $runs=@();$sessions=@();$common=@{workspace=$root;resume=$false;providerId='offline-capacity';model='offline-model';effort='low';maxTurns=137;permissionMode='readonly';attachments=@();allowedDirs=@();allowedTools=@();disallowedTools=@()}
 for($index=0;$index-lt4;$index++){$session=[guid]::NewGuid().ToString();$sessions+=$session;$body=$common.Clone();$body.prompt="run-center-slow-capacity-$index";$body.sessionId=$session;$body.claudeSessionId=$session;$runs+=Api $connection '/api/chat/start' 'POST' $body}
 $fifth=[guid]::NewGuid().ToString();$fifthBody=$common.Clone();$fifthBody.prompt='capacity-fifth';$fifthBody.sessionId=$fifth;$fifthBody.claudeSessionId=$fifth
 $full=Api-Status $connection '/api/chat/start' $fifthBody;if($full.Status-ne202-or-not$full.Body.Contains('worker_capacity_queued')){throw("Capacity response mismatch: $($full.Status) $($full.Body)")}
 $queued=($full.Body|ConvertFrom-Json).item
 foreach($run in $runs){$poll=Api $connection "/api/chat/poll/$($run.jobId)?after=0";if($poll.status.state-ne'running'){throw 'Capacity overflow terminated an existing worker'}}
 $deleteResponse=Invoke-WebRequest -UseBasicParsing -SkipHttpErrorCheck -Uri ($connection.Base+"/api/sessions/$fifth") -Headers $connection.Headers -Method DELETE -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes((@{workspace=$root;transcriptIds=@()}|ConvertTo-Json -Compress)))
 if([int]$deleteResponse.StatusCode-ne409-or-not([string]$deleteResponse.Content).Contains('session_has_background_work')){throw 'Queued session could be permanently deleted before its work started'}
 Api $connection "/api/chat/stop/$($runs[0].jobId)" 'POST'|Out-Null
 $script:stage='fifth Run start'
 $fifthRun=Wait-Until {try{$jsonText=(Invoke-WebRequest -UseBasicParsing -Uri ($connection.Base+'/api/chat/runs') -Headers $connection.Headers).Content;$array=[Newtonsoft.Json.Linq.JArray]::Parse($jsonText);foreach($token in $array){if([string]$token['sessionId'] -eq $fifth){return [string]$token['id']}}}catch{};''} {param($v) -not [string]::IsNullOrWhiteSpace($v)}
 $requestPath=Join-Path $root ".claude-gui-v2\runs\$fifthRun\request.json";$script:stage='fifth request evidence';$request=Wait-Until {try{Get-Content -LiteralPath $requestPath -Raw -Encoding UTF8|ConvertFrom-Json}catch{$null}} {param($v) $null -ne $v}
 if([bool]$request.resume -ne $false -or [int]$request.maxTurns -ne 137){throw('Queued request mutated resume/maxTurns: '+($request|ConvertTo-Json -Depth 8 -Compress))}
 foreach($run in @($runs|Select-Object -Skip 1)){Api $connection "/api/chat/stop/$($run.jobId)" 'POST'|Out-Null};Api $connection "/api/chat/stop/$fifthRun" 'POST'|Out-Null
 $rapidSession=[guid]::NewGuid().ToString();$rapidBody=$common.Clone();$rapidBody.sessionId=$rapidSession;$rapidBody.claudeSessionId=$rapidSession
 for($turn=0;$turn-lt12;$turn++){
  $rapidBody.prompt="rapid-turn-$turn";$rapid=Api $connection '/api/chat/start' 'POST' $rapidBody
  $script:stage="rapid turn $turn"
  $completed=Wait-Until {Api $connection "/api/chat/poll/$($rapid.jobId)?after=$($rapid.eventCursor)"} {param($v)$v.status.state-eq'completed'}
  if(-not($completed.lines|ConvertTo-Json -Depth 12 -Compress).Contains("rapid-turn-$turn")){throw 'A fast result or reused turn was lost'}
 }
 # Force a new process by changing effort; explicit continuation must survive
 # even when this synthetic worker has no on-disk Claude transcript.
 for($turn=0;$turn-lt5;$turn++){
  $rapidBody.resume=$true;$rapidBody.effort=if($turn%2-eq0){'high'}else{'low'};$rapidBody.prompt="restart-resume-turn-$turn"
  $resumed=Api $connection '/api/chat/start' 'POST' $rapidBody
  $script:stage="restarted continuation $turn"
  $done=Wait-Until {Api $connection "/api/chat/poll/$($resumed.jobId)?after=$($resumed.eventCursor)"} {param($v)$v.status.state-eq'completed'}
  $saved=Get-Content (Join-Path $root ('.claude-gui-v2/runs/'+$resumed.jobId+'/request.json')) -Raw|ConvertFrom-Json
  if(-not$saved.resume){throw 'Explicit continuation became duplicate session creation after process restart'}
 }
 Api $connection '/api/settings' 'POST' @{maxConcurrentWorkers=2}|Out-Null
 $client=[Net.Http.HttpClient]::new();foreach($key in $connection.Headers.Keys){$client.DefaultRequestHeaders.Add($key,[string]$connection.Headers[$key])}
 $burstSessions=@();$pending=@()
 try{
  for($index=0;$index-lt5;$index++){
   $session=[guid]::NewGuid().ToString();$burstSessions+=$session;$body=$common.Clone();$body.prompt="concurrency-burst-$index";$body.sessionId=$session;$body.claudeSessionId=$session;$body.requestId='burst-'+$session
   $content=[Net.Http.StringContent]::new(($body|ConvertTo-Json -Depth 12 -Compress),[Text.Encoding]::UTF8,'application/json')
   $pending+=@{Task=$client.PostAsync($connection.Base+'/api/chat/start',$content);Content=$content}
  }
  $started=0;$queuedCount=0
  foreach($entry in $pending){$response=$entry.Task.GetAwaiter().GetResult();try{$data=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult()|ConvertFrom-Json;if([int]$response.StatusCode-eq202-and$data.queued){$queuedCount++}elseif($response.IsSuccessStatusCode-and$data.jobId){$started++}else{throw 'Concurrent startup rejected unexpectedly'}}finally{$response.Dispose();$entry.Content.Dispose()}}
  if($started-ne2-or$queuedCount-ne3){throw "Concurrent gate exceeded configured limit: started=$started queued=$queuedCount"}
  $script:stage='five burst runs complete'
  $end=(Get-Date).AddSeconds(30)
  do{
   $snapshot=Api $connection '/api/bootstrap'
   if($snapshot.workerCapacity.active-gt2-or$snapshot.workerCapacity.limit-ne2){throw 'Capacity snapshot violated configured limit'}
   $done=0
   foreach($path in Get-ChildItem -LiteralPath (Join-Path $root '.claude-gui-v2/runs') -Directory){$requestPath=Join-Path $path.FullName 'request.json';$statusPath=Join-Path $path.FullName 'status.json';if(-not(Test-Path -LiteralPath $requestPath)-or-not(Test-Path -LiteralPath $statusPath)){continue};$request=$null;try{$request=Get-Content -LiteralPath $requestPath -Raw|ConvertFrom-Json}catch{continue};if($burstSessions-contains$request.guiSessionId){try{$status=Get-Content -LiteralPath $statusPath -Raw|ConvertFrom-Json}catch{continue};if($status.state-eq'failed'-or$status.state-eq'cancelled'){throw 'Concurrent worker was terminated'};if($status.state-eq'completed'){$done++}}}
   if($done-eq5){break};Start-Sleep -Milliseconds 120
  }while((Get-Date)-lt$end)
  if($done-ne5){throw 'Concurrent burst queue did not fully drain'}
 }finally{$client.Dispose()}
 [pscustomobject]@{WorkerLimit=4;Capacity202='OK';AutomaticQueueContract='OK';ExistingWorkersPreserved='OK';QueuedDeletionGuard='OK';ResumePreserved=$true;RapidTurns=12;BurstRequests=5;ConfiguredBurstLimit=2;BurstCompleted=5;MaxTurns=137;QueuedRunId=$fifthRun;Workspace=$root}|Format-List
}finally{if($connection -and $connection.Runtime.pid){Stop-Process -Id ([int]$connection.Runtime.pid) -Force -ErrorAction SilentlyContinue};Get-CimInstance Win32_Process|Where-Object{$_.ExecutablePath -eq $fake}|ForEach-Object{Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue}}
