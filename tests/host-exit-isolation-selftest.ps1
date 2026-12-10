param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('host-exit-isolation-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$dependencies=& (Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1')
$driver=Join-Path $root 'host-exit-test.exe'
& $dependencies.Compiler /nologo /target:exe /platform:x64 /reference:System.Windows.Forms.dll /reference:System.Core.dll "/out:$driver" (Join-Path $PSScriptRoot 'host-exit-isolation-selftest.cs')
if($LASTEXITCODE-ne0){throw 'Host exit fixture compilation failed'}
& $driver ([IO.Path]::GetFullPath($Executable)) (Join-Path $root 'workspace')
if($LASTEXITCODE-ne0){throw 'Host exit isolation regression failed'}
