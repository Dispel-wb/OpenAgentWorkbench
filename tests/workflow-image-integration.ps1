param([Parameter(Mandatory=$true)][string]$Executable,[Parameter(Mandatory=$true)][string]$OutputDir,[switch]$Browser)
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Path $OutputDir -Force|Out-Null
$root=Join-Path ([IO.Path]::GetTempPath()) ('image-workflow-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root|Out-Null
$portFile=Join-Path $root 'fixture-port'
Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(2,2);$bitmap.SetPixel(0,0,[Drawing.Color]::Green);$memory=[IO.MemoryStream]::new();$bitmap.Save($memory,[Drawing.Imaging.ImageFormat]::Png);$png=[Convert]::ToBase64String($memory.ToArray());$bitmap.Dispose();$memory.Dispose()
$fixture=Start-Process (Get-Command node).Source -ArgumentList @(('"'+(Join-Path $PSScriptRoot 'workflow-image-fixture.js')+'"'),('"'+$portFile+'"'),$png) -WindowStyle Hidden -PassThru
$hostProcess=$null
try{
 $deadline=(Get-Date).AddSeconds(15);while(!(Test-Path $portFile)-and(Get-Date)-lt$deadline){Start-Sleep -Milliseconds 50}
 $port=[int](Get-Content $portFile -Raw)
 $start=[Diagnostics.ProcessStartInfo]::new([IO.Path]::GetFullPath($Executable),'--host');$start.UseShellExecute=$false;$start.CreateNoWindow=$true
 $start.Environment['CLAUDE_GUI_WORKSPACE']=$root;$start.Environment['CLAUDE_GUI_ROOT']=$root;$start.Environment['CLAUDE_GUI_TEST_MODE']='1';$start.Environment['CLAUDE_GUI_MUTEX_SCOPE']='image-workflow-'+[guid]::NewGuid().ToString('N')
 $hostProcess=[Diagnostics.Process]::Start($start)
 $runtimePath=Join-Path $root '.claude-gui-v2/runtime-state.json';$deadline=(Get-Date).AddSeconds(20)
 do{Start-Sleep -Milliseconds 100;$runtime=if(Test-Path $runtimePath){Get-Content $runtimePath -Raw|ConvertFrom-Json}else{$null}}while((!$runtime-or$runtime.state-ne'running')-and(Get-Date)-lt$deadline)
 if(!$runtime-or$runtime.state-ne'running'){throw 'Host startup failed'}
 Add-Type -AssemblyName System.Security
 $secret=[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($runtime.authProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
 $headers=@{'X-Desktop-Secret'=$secret;'X-Workbench-Protocol'='2'};$base="http://127.0.0.1:$($runtime.port)"
 function Post($route,$body){Invoke-RestMethod ($base+$route) -Headers $headers -Method Post -ContentType application/json -Body ([Text.Encoding]::UTF8.GetBytes(($body|ConvertTo-Json -Depth 15 -Compress))) -TimeoutSec 20}
 Post '/api/providers' @{id='workflow-fixture';name='Workflow fixture';token='fixture-workflow-token';authStyle='bearer';text=@{enabled=$true;protocol='openai';baseUrl="http://127.0.0.1:$port/v1";models=@('fixture-text')};image=@{enabled=$false;protocol='openai-images';baseUrl="http://127.0.0.1:$port/v1";models=@('fixture-image')}}|Out-Null
 Post '/api/providers' @{id='workflow-image-fixture';name='Image service fixture';token='fixture-image-token';authStyle='bearer';text=@{enabled=$false;protocol='openai';models=@()};image=@{enabled=$true;protocol='openai-images';baseUrl="http://127.0.0.1:$port/v1";models=@('fixture-image')}}|Out-Null
 $session=[guid]::NewGuid().ToString()
 $job=Post '/api/chat/start' @{workerHarness='api';workspace=$root;providerId='workflow-fixture';model='fixture-text';prompt='WORKFLOW_FIXTURE: create an image and use it in a page';permissionMode='edit';sessionId=$session;imageWorkflow=@{enabled=$true;providerId='workflow-image-fixture';model='fixture-image';maxImages=1}}
 $deadline=(Get-Date).AddSeconds(45)
 do{Start-Sleep -Milliseconds 150;$poll=Invoke-RestMethod "$base/api/chat/poll/$($job.jobId)?after=0" -Headers $headers;$terminal=@($poll.lines|ForEach-Object{$_|ConvertFrom-Json}|Where-Object type -eq result)}while(($terminal.Count-eq0-or$poll.status.state-notin@('completed','failed','cancelled'))-and(Get-Date)-lt$deadline)
 if($poll.status.state-ne'completed'-or$terminal.Count-eq0-or$terminal[-1].is_error){$poll|ConvertTo-Json -Depth 8|Set-Content (Join-Path $OutputDir 'failed-poll.json');throw 'Direct API workflow did not complete'}
 $runDir=Join-Path $root ".claude-gui-v2/runs/$($job.jobId)";$request=Get-Content (Join-Path $runDir 'request.json') -Raw|ConvertFrom-Json
 $page=Join-Path $request.workspace 'workflow-result.html'
 if(!(Test-Path $page)-or(Get-Content $page -Raw)-notmatch'WORKFLOW_COMPLETE'){throw 'Agent did not continue with page creation'}
 $grant=Get-Content (Join-Path $runDir 'workflow-image.json') -Raw|ConvertFrom-Json
 $result=$grant.requests.image_once.result
 if(!(Test-Path -LiteralPath $result.path)-or$grant.used-ne1){throw 'Generated artifact or budget missing'}
 $stats=Invoke-RestMethod "http://127.0.0.1:$port/stats";if($stats.images-ne1-or$stats.turns-ne3){throw 'Image generated more than once or workflow did not continue'}
 $choices=Invoke-RestMethod "$base/api/workbench/runtime/agents" -Headers $headers
 if(!($choices.choices|Where-Object{$_.id-eq'api'-and$_.features.workflowImages})){throw 'Built-in core capabilities missing'}
 $setup=Invoke-RestMethod "$base/api/workbench/runtime/setup" -Headers $headers
 if(!($setup|Where-Object{$_.id-eq'pi'-and$_.automaticScripts-eq$false})){throw 'Runtime installation plan missing'}
 $installRejected=$false;try{Post '/api/workbench/runtime/setup' @{id='pi';accepted=$true}|Out-Null}catch{$installRejected=$true};if(!$installRejected){throw 'Test attempted real installation'}
 $invalidGrant=$false;try{Invoke-RestMethod "$base/api/workflow/image/generate" -Method Post -ContentType application/json -Body '{"prompt":"bad","requestId":"wrong"}' -Headers @{'X-Workflow-Run'=$job.jobId;'X-Workflow-Token'='invalid'}|Out-Null}catch{$invalidGrant=$true};if(!$invalidGrant){throw 'Invalid image grant accepted'}
 [ordered]@{state='passed';candidateSha256=(Get-FileHash $Executable).Hash;imageRequests=$stats.images;modelTurns=$stats.turns;pageCreated=$true;artifactExists=$true;quotaUsed=$grant.used;invalidGrantRejected=$true;runtimeInstallGuarded=$true;root=$root}|ConvertTo-Json -Depth 5|Set-Content (Join-Path $OutputDir 'summary.json') -Encoding utf8
 # Permissions are enforced even if a model returns an unadvertised tool call.
 foreach($case in @(@{prompt='ESCAPE_FIXTURE';mode='edit'},@{prompt='READONLY_FIXTURE';mode='readonly'},@{prompt='IMAGE_DENIED_FIXTURE';mode='edit'})){
  $blocked=Post '/api/chat/start' @{workerHarness='api';workspace=$root;providerId='workflow-fixture';model='fixture-text';prompt=$case.prompt;permissionMode=$case.mode;sessionId=[guid]::NewGuid().ToString()}
  $deadline=(Get-Date).AddSeconds(20)
  do{Start-Sleep -Milliseconds 100;$bp=Invoke-RestMethod "$base/api/chat/poll/$($blocked.jobId)?after=0" -Headers $headers -TimeoutSec 10}while($bp.status.state-notin@('completed','failed')-and(Get-Date)-lt$deadline)
  if($bp.status.state-ne'completed'-or($bp.lines-join' ')-notmatch'POLICY_DENIED_EXPECTED'){throw "Policy case did not finish safely: $($case.prompt)"}
 }
 if(Test-Path (Join-Path (Split-Path $root -Parent) 'escape-outside.txt')){throw 'Workspace traversal wrote outside project'}
 foreach($badPlan in @(@{id='unknown';accepted=$true},@{id='node';accepted=$false},@{id='claude';accepted=$true})){
  $denied=$false;try{Post '/api/workbench/runtime/setup' $badPlan|Out-Null}catch{$denied=$true};if(!$denied){throw 'Unapproved or unsupported installer was started'}
 }
 # Keep a parent task active while exercising the task-scoped capability directly.
 $hold=Post '/api/chat/start' @{workerHarness='api';workspace=$root;providerId='workflow-fixture';model='fixture-text';prompt='HOLD_FIXTURE';permissionMode='edit';sessionId=[guid]::NewGuid().ToString();imageWorkflow=@{enabled=$true;providerId='workflow-image-fixture';model='fixture-image';maxImages=1}}
 $holdDir=Join-Path $root ".claude-gui-v2/runs/$($hold.jobId)"
 $client=Get-Content (Join-Path $holdDir 'workflow-image-client.json') -Raw|ConvertFrom-Json
 $capability=[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($client.tokenProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
 $toolHeaders=@{'X-Workflow-Run'=$hold.jobId;'X-Workflow-Token'=$capability}
 function ImageCall($body){Invoke-RestMethod "$base/api/workflow/image/generate" -Headers $toolHeaders -Method Post -ContentType application/json -Body ($body|ConvertTo-Json -Compress) -TimeoutSec 20}
 $first=ImageCall @{prompt='Idempotency test';requestId='same-request'}
 $again=ImageCall @{prompt='Idempotency test';requestId='same-request'}
 if($first.artifactId-ne$again.artifactId){throw 'Duplicate call created another job'}
 $quotaDenied=$false;try{ImageCall @{prompt='Another image';requestId='another-request'}|Out-Null}catch{$quotaDenied=$true}
 $changedDenied=$false;try{ImageCall @{prompt='Different prompt';requestId='same-request'}|Out-Null}catch{$changedDenied=$true}
 if(!$quotaDenied-or!$changedDenied){throw 'Quota or request-parameter binding bypassed'}
 $badTokenDenied=$false;try{Invoke-RestMethod "$base/api/workflow/image/generate" -Method Post -ContentType application/json -Body '{"prompt":"test","requestId":"bad-token"}' -Headers @{'X-Workflow-Run'=$hold.jobId;'X-Workflow-Token'='wrong'}|Out-Null}catch{$badTokenDenied=$true}
 if(!$badTokenDenied){throw 'Active parent accepted wrong token'}
 Post ("/api/chat/stop/"+$hold.jobId) @{}|Out-Null
 $cancelDenied=$false;try{ImageCall @{prompt='Idempotency test';requestId='same-request'}|Out-Null}catch{$cancelDenied=$true}
 if(!$cancelDenied){throw 'Finished parent retained image grant'}
 $after=Invoke-RestMethod "http://127.0.0.1:$port/stats";if($after.images-ne2){throw 'Duplicate, denied or cancelled calls generated images'}
 # Cancel while the image service has accepted a request but has not returned its pixels.
 $during=Post '/api/chat/start' @{workerHarness='api';workspace=$root;providerId='workflow-fixture';model='fixture-text';prompt='HOLD_FIXTURE';permissionMode='edit';sessionId=[guid]::NewGuid().ToString();imageWorkflow=@{enabled=$true;providerId='workflow-image-fixture';model='fixture-image';maxImages=1}}
 $duringDir=Join-Path $root ".claude-gui-v2/runs/$($during.jobId)"
 $duringClient=Get-Content (Join-Path $duringDir 'workflow-image-client.json') -Raw|ConvertFrom-Json
 $duringSecret=[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($duringClient.tokenProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
 $beforeImages=@(Get-ChildItem (Join-Path $root '生成图片') -Filter '*.png' -ErrorAction SilentlyContinue).Count
 $clientHttp=[Net.Http.HttpClient]::new([Net.Http.HttpClientHandler]@{UseProxy=$false})
 try{
  $httpRequest=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post,"$base/api/workflow/image/generate")
  $httpRequest.Headers.Add('X-Workflow-Run',$during.jobId);$httpRequest.Headers.Add('X-Workflow-Token',$duringSecret)
  $httpRequest.Content=[Net.Http.StringContent]::new('{"prompt":"SLOW_IMAGE","requestId":"during-cancel"}',[Text.Encoding]::UTF8,'application/json')
  $pending=$clientHttp.SendAsync($httpRequest);$deadline=(Get-Date).AddSeconds(5)
  do{Start-Sleep -Milliseconds 50;$currentStats=Invoke-RestMethod "http://127.0.0.1:$port/stats"}while($currentStats.images-lt3-and(Get-Date)-lt$deadline)
  Post ("/api/chat/stop/"+$during.jobId) @{}|Out-Null
  if(!$pending.Wait(5000)-or$pending.Result.IsSuccessStatusCode){throw 'Cancellation did not stop the in-flight image tool'}
  Start-Sleep -Milliseconds 250
  if(@(Get-ChildItem (Join-Path $root '生成图片') -Filter '*.png' -ErrorAction SilentlyContinue).Count-ne$beforeImages){throw 'Late cancelled image was attached'}
 }finally{$clientHttp.Dispose()}
 [ordered]@{state='passed';candidateSha256=(Get-FileHash $Executable).Hash;idempotent=$true;quotaEnforced=$true;requestParametersBound=$true;activeParentTokenChecked=$true;cancelRevokes=$true;inFlightCancel=$true;actualImageCalls=3}|ConvertTo-Json|Set-Content (Join-Path $OutputDir 'authorization.json') -Encoding utf8
 if($Browser){
  $env:CLAUDE_UI_BASE_URL=$base;$env:CLAUDE_UI_SECRET=$secret;$env:CLAUDE_UI_OUTPUT_DIR=[IO.Path]::GetFullPath($OutputDir)
  & node (Join-Path $PSScriptRoot 'runtime-workflow-browser.js')
  if($LASTEXITCODE){throw 'Runtime and workflow browser check failed'}
 }
 Write-Output 'PASS direct API -> image API -> artifact -> page -> continued reply, authorization and installation guard'
}finally{if($hostProcess-and!$hostProcess.HasExited){$hostProcess.Kill();$hostProcess.WaitForExit()};if(!$fixture.HasExited){$fixture.Kill();$fixture.WaitForExit()}}
