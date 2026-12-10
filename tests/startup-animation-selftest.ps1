param([Parameter(Mandatory=$true)][string]$Executable,[Parameter(Mandatory=$true)][string]$OutputDir)
$ErrorActionPreference='Stop';[IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDir))|Out-Null
$deps=&(Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1');$driver=Join-Path ([IO.Path]::GetFullPath($OutputDir)) 'startup-animation-test.exe'
&$deps.Compiler /nologo /target:exe /platform:x64 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll "/out:$driver" (Join-Path $PSScriptRoot 'startup-animation-selftest.cs')
if($LASTEXITCODE-ne0){throw 'Cold frame fixture compilation failed'}
&$driver ([IO.Path]::GetFullPath($Executable)) ([IO.Path]::GetFullPath($OutputDir))
if($LASTEXITCODE-ne0){throw 'Cold frame fixture failed'}
