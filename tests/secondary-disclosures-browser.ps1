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
  node (Join-Path $PSScriptRoot 'secondary-disclosures-browser.js')
  if($LASTEXITCODE-ne 0){throw 'Remediation browser test failed'}
  $summaryPath=Join-Path ([IO.Path]::GetFullPath($OutputDir)) 'summary.json'
  $summary=Get-Content -LiteralPath $summaryPath -Raw -Encoding UTF8|ConvertFrom-Json
  $summary|Add-Member candidateSha256 (Get-FileHash -LiteralPath $Executable -Algorithm SHA256).Hash -Force
  $summary|Add-Member executableName ([IO.Path]::GetFileName($Executable)) -Force
  $summary|Add-Member verifiedAt ([DateTimeOffset]::Now.ToString('o')) -Force
  $summary|Add-Member startupSynchronization 'interfaceReady' -Force
  $summary|Add-Member testScriptSha256 (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'secondary-disclosures-browser.js')).Hash -Force
  [IO.File]::WriteAllText($summaryPath,($summary|ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
} finally {
  Remove-Item Env:WORKBENCH_QWEN_EXE -ErrorAction SilentlyContinue
  if($hostProcess-and-not$hostProcess.HasExited){Stop-Process -Id $hostProcess.Id -Force -ErrorAction SilentlyContinue}
  Remove-Item Env:CLAUDE_GUI_WORKSPACE,Env:CLAUDE_GUI_ROOT,Env:CLAUDE_GUI_TEST_MODE,Env:CLAUDE_GUI_MUTEX_SCOPE,Env:CLAUDE_UI_BASE_URL,Env:CLAUDE_UI_SECRET,Env:CLAUDE_UI_OUTPUT_DIR -ErrorAction SilentlyContinue
  Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
