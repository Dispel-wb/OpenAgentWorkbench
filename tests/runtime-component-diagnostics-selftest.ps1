param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$sourceRoot=Split-Path $PSScriptRoot -Parent
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('oa-diagnostic-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$compiler=Join-Path $sourceRoot '.packages/microsoft.net.compilers.toolset/4.14.0/tasks/net472/csc.exe'
$json=Join-Path $sourceRoot '.packages/newtonsoft.json/13.0.3/lib/net45/Newtonsoft.Json.dll'
$exe=Join-Path $scratch 'test.exe'
& $compiler /nologo /target:exe /langversion:latest "/out:$exe" "/reference:$json" (Join-Path $PSScriptRoot 'runtime-component-diagnostics-selftest.cs')
if($LASTEXITCODE-ne 0){throw 'Runtime diagnostics compilation failed'}
Copy-Item -LiteralPath $json -Destination (Join-Path $scratch 'Newtonsoft.Json.dll')
& $exe ([IO.Path]::GetFullPath($Executable)) (Join-Path $scratch 'data')
if($LASTEXITCODE-ne 0){throw 'Runtime diagnostics test failed'}
