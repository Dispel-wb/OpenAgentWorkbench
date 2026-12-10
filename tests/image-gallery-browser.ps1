param([Parameter(Mandatory=$true)][string]$Executable,[string]$OutputDir='build/remediation-review')
$ErrorActionPreference='Stop'
$root=[IO.Path]::Combine([IO.Path]::GetTempPath(),'agent-locale-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$dependencies=&(Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1')
$fake=Join-Path $root 'qwen-fixture.exe'
& $dependencies.Compiler /nologo /target:exe /platform:x64 "/out:$fake" "/reference:$($dependencies.Json)" (Join-Path $PSScriptRoot 'fake-acp-worker.cs')
if($LASTEXITCODE-ne0){throw 'Browser ACP fixture build failed'}
Copy-Item -LiteralPath $dependencies.Json -Destination (Join-Path $root 'Newtonsoft.Json.dll')
$env:WORKBENCH_QWEN_EXE=$fake
$hostProcess=$null
try {
  $env:CLAUDE_GUI_WORKSPACE=$root
  $env:CLAUDE_GUI_ROOT=$root
  $env:CLAUDE_GUI_TEST_MODE='1'
  $env:CLAUDE_GUI_MUTEX_SCOPE='locale-'+[guid]::NewGuid().ToString('N')
  $hostProcess=Start-Process -FilePath ([IO.Path]::GetFullPath($Executable)) -ArgumentList '--host' -WorkingDirectory $root -WindowStyle Hidden -PassThru
  $stateFile=Join-Path $root '.claude-gui-v2\runtime-state.json'
  $limit=(Get-Date).AddSeconds(30)
  do {Start-Sleep -Milliseconds 100;try {$state=Get-Content $stateFile -Raw|ConvertFrom-Json} catch {$state=$null}} while (($null-eq$state-or$state.state-ne'running')-and(Get-Date)-lt$limit)
  if($null-eq$state-or$state.state-ne'running'){throw 'Host did not start'}
  Add-Type -AssemblyName System.Security
  $plain=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([string]$state.authProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
  $env:CLAUDE_UI_BASE_URL="http://127.0.0.1:$($state.port)"
  $env:CLAUDE_UI_SECRET=[Text.Encoding]::UTF8.GetString($plain)
  $env:CLAUDE_UI_OUTPUT_DIR=[IO.Path]::GetFullPath($OutputDir)
  node (Join-Path $PSScriptRoot 'image-gallery-browser.js')
  if($LASTEXITCODE-ne 0){throw 'Remediation browser test failed'}
  Stop-Process -Id $hostProcess.Id -Force
  $hostProcess.WaitForExit(5000) | Out-Null
  $hostProcess=Start-Process -FilePath ([IO.Path]::GetFullPath($Executable)) -ArgumentList '--host' -WorkingDirectory $root -WindowStyle Hidden -PassThru
  $limit=(Get-Date).AddSeconds(30)
  do {Start-Sleep -Milliseconds 100;try {$state=Get-Content $stateFile -Raw|ConvertFrom-Json} catch {$state=$null}} while (($null-eq$state-or$state.state-ne'running'-or$state.pid-ne$hostProcess.Id)-and(Get-Date)-lt$limit)
  if($state.pid-ne$hostProcess.Id-or$state.state-ne'running'){throw 'Restarted Host did not come online'}
  $plain=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([string]$state.authProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
  $headers=@{'X-Desktop-Secret'=[Text.Encoding]::UTF8.GetString($plain);'X-Workbench-Protocol'='2'}
  $base="http://127.0.0.1:$($state.port)"
  $saved=Invoke-RestMethod "$base/api/image/gallery" -Headers $headers
  if(@($saved).Count-ne1 -or $saved[0].prompt-ne'  三层线环测试  ' -or $saved[0].providerName-ne'Local fixture'){throw 'Gallery metadata or deletion did not survive Host restart'}
  $name=[uri]::EscapeDataString([string]$saved[0].id)
  $file=Invoke-WebRequest "$base/api/image/gallery/$name" -Headers $headers
  if($file.StatusCode-ne200 -or $file.RawContentLength-lt12){throw 'Gallery original unavailable after Host restart'}
  $images=Join-Path $root '生成图片'
  $oldName='生成图片-20261001-010203-12abcd34.png'
  Copy-Item -LiteralPath (Join-Path $images $saved[0].id) -Destination (Join-Path $images $oldName)
  $rows=Invoke-RestMethod "$base/api/image/gallery" -Headers $headers
  $old=$rows | Where-Object id -eq $oldName
  if(-not $old.legacy -or $old.prompt -or $old.providerName -cne '未记录 API'){throw 'Legacy image must be visible without fabricated metadata'}
  @{providerId='image-fixture';token='fixture-must-never-be-returned';tokenEncrypted='fixture-opaque'} |
    ConvertTo-Json | Set-Content -LiteralPath ((Join-Path $images $oldName)+'.gallery.json') -Encoding utf8
  $rows=Invoke-RestMethod "$base/api/image/gallery" -Headers $headers
  $old=$rows | Where-Object id -eq $oldName
  if($old.providerName -cne 'Local fixture'){throw 'Old gallery provider ID was not resolved to its saved display name'}
  if($old.PSObject.Properties.Name -match '^(providerId|token|tokenEncrypted)$'){throw 'Internal provider or credential fields were returned by gallery'}
  $deleteTask=[guid]::NewGuid().ToString()
  $deleteFile='生成图片-20261001-010203-acde1234.png'
  $deletePath=Join-Path $images $deleteFile
  Copy-Item -LiteralPath (Join-Path $images $saved[0].id) -Destination $deletePath
  @{sessionId=$deleteTask;prompt='Deletion fixture'} | ConvertTo-Json | Set-Content -LiteralPath ($deletePath+'.gallery.json') -Encoding utf8
  $body=@{workspace=$root;deleteImages=$true;transcriptIds=@()} | ConvertTo-Json -Compress
  $deleted=Invoke-RestMethod "$base/api/sessions/$deleteTask" -Headers $headers -Method Delete -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body))
  if($deleted.imagesDeleted-ne1 -or (Test-Path -LiteralPath $deletePath) -or -not (Test-Path -LiteralPath (Join-Path $images $saved[0].id))){throw 'Selected task image deletion failed or affected unrelated images'}
  Write-Output 'PASS legacy generated image discovery'
  Write-Output 'PASS Gallery image and metadata survive Host restart'
  $summaryPath=Join-Path ([IO.Path]::GetFullPath($OutputDir)) 'summary.json'
  $summary=Get-Content -LiteralPath $summaryPath -Raw -Encoding UTF8|ConvertFrom-Json
  $summary|Add-Member hostRestart $true -Force
  $summary|Add-Member legacyDiscovery $true -Force
  $summary|Add-Member legacyProviderNameAndSafeResponse $true -Force
  $summary|Add-Member explicitSourceImageDeletion $true -Force
  $summary|Add-Member candidateSha256 (Get-FileHash -LiteralPath $Executable -Algorithm SHA256).Hash -Force
  $summary|Add-Member executableName ([IO.Path]::GetFileName($Executable)) -Force
  $summary|Add-Member verifiedAt ([DateTimeOffset]::Now.ToString('o')) -Force
  $summary|Add-Member startupSynchronization 'interfaceReady' -Force
  $summary|Add-Member testScriptSha256 (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'image-gallery-browser.js')).Hash -Force
  [IO.File]::WriteAllText($summaryPath,($summary|ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
} finally {
  Remove-Item Env:WORKBENCH_QWEN_EXE -ErrorAction SilentlyContinue
  if($hostProcess-and-not$hostProcess.HasExited){Stop-Process -Id $hostProcess.Id -Force -ErrorAction SilentlyContinue}
  Remove-Item Env:CLAUDE_GUI_WORKSPACE,Env:CLAUDE_GUI_ROOT,Env:CLAUDE_GUI_TEST_MODE,Env:CLAUDE_GUI_MUTEX_SCOPE,Env:CLAUDE_UI_BASE_URL,Env:CLAUDE_UI_SECRET,Env:CLAUDE_UI_OUTPUT_DIR -ErrorAction SilentlyContinue
  Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
