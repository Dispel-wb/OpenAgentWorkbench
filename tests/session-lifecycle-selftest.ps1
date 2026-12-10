param([string]$DependencyRoot='', [ValidateSet('lifecycle','cleanup','apply','desktop')][string]$Suite='lifecycle')
$ErrorActionPreference='Stop'
$sourceRoot=Split-Path $PSScriptRoot -Parent
if(!$DependencyRoot){$DependencyRoot=Join-Path $sourceRoot '.packages'}
$compiler=Join-Path $DependencyRoot 'microsoft.net.compilers.toolset/4.14.0/tasks/net472/csc.exe'
$json=Join-Path $DependencyRoot 'newtonsoft.json/13.0.3/lib/net45/Newtonsoft.Json.dll'
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('oa-test-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$exe=Join-Path $scratch 'test.exe'
$sources=@((Join-Path $PSScriptRoot 'session-lifecycle-selftest.cs'),(Join-Path $sourceRoot 'native/SessionLifecycle.cs'))
$main='ClaudeCodeWorkbench.SessionLifecycleTest'
if($Suite-eq 'cleanup'){$sources+=@((Join-Path $PSScriptRoot 'workspace-cleanup-safety-selftest.cs'),(Join-Path $sourceRoot 'native/ApiServer.SessionLifecycle.cs'));$main='ClaudeCodeWorkbench.CleanupSafetyTest'}
if($Suite-eq 'apply'){$sources+=@((Join-Path $PSScriptRoot 'task-apply-policy-selftest.cs'),(Join-Path $sourceRoot 'native/TaskWorkspaceManager.cs'));$main='ClaudeCodeWorkbench.TaskApplyPolicyTest'}
if($Suite-eq 'desktop'){$sources+=@((Join-Path $PSScriptRoot 'desktop-asar-selftest.cs'),(Join-Path $sourceRoot 'native/DesktopAsar.cs'),(Join-Path $sourceRoot 'native/DesktopAgentDiscovery.cs'));$main='ClaudeCodeWorkbench.DesktopAsarTest'}
& $compiler /nologo /target:exe /langversion:latest "/main:$main" "/out:$exe" "/reference:$json" @sources
if($LASTEXITCODE-ne 0){throw 'Lifecycle test compilation failed'}
Copy-Item -LiteralPath $json -Destination (Join-Path $scratch 'Newtonsoft.Json.dll')
& $exe (Join-Path $scratch 'data')
if($LASTEXITCODE-ne 0){throw 'Lifecycle test failed'}
