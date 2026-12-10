$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dep=& (Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1')
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('openagent-asar-test-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$exe=Join-Path $scratch 'test.exe'
& $dep.Compiler /nologo /target:exe /langversion:latest /main:ClaudeCodeWorkbench.DesktopAsarTest "/out:$exe" "/reference:$($dep.Json)" (Join-Path $PSScriptRoot 'session-lifecycle-selftest.cs') (Join-Path $PSScriptRoot 'desktop-asar-selftest.cs') (Join-Path $root 'native/SessionLifecycle.cs') (Join-Path $root 'native/DesktopAsar.cs') (Join-Path $root 'native/DesktopAgentDiscovery.cs')
if($LASTEXITCODE-ne0){throw 'Desktop ASAR selftest compilation failed'}
Copy-Item -LiteralPath $dep.Json -Destination (Join-Path $scratch 'Newtonsoft.Json.dll')
& $exe (Join-Path $scratch 'data')
if($LASTEXITCODE-ne0){throw 'Desktop ASAR selftest failed'}
