param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$deps=&(Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1')
$root=Join-Path ([IO.Path]::GetTempPath()) ('probe-cache-'+[guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory($root)|Out-Null
$source=Join-Path $root 'probe.cs';$fake=Join-Path $root 'probe.exe';$log=Join-Path $root 'calls.log'
[IO.File]::WriteAllText($source,'using System;using System.IO;class Probe{static void Main(){File.AppendAllText(Environment.GetEnvironmentVariable("OA_PROBE_LOG"),"call\n");Console.WriteLine("1.2.3 test help");}}')
&$deps.Compiler /nologo /target:exe "/out:$fake" $source
if($LASTEXITCODE-ne0){throw 'Probe fixture compilation failed'}
$env:OA_PROBE_LOG=$log
$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$flags=[Reflection.BindingFlags]'Static,NonPublic'
$paths=$a.GetType('ClaudeCodeWorkbench.AppPaths');$paths.GetField('<Workspace>k__BackingField',$flags).SetValue($null,[string]$root)
$m=$a.GetType('ClaudeCodeWorkbench.AcpWorkerCatalog').GetMethod('Probe',$flags)
for($i=0;$i-lt10;$i++){$result=$m.Invoke($null,[object[]]@([string]$fake,[string[]]@('--version')));if(-not$result.Contains('1.2.3')){throw 'Cached result changed'}}
if(@(Get-Content $log).Count-ne1){throw 'Identical probe spawned multiple processes'}
[IO.File]::SetLastWriteTimeUtc($fake,[DateTime]::UtcNow.AddSeconds(2))
$null=$m.Invoke($null,[object[]]@([string]$fake,[string[]]@('--version')))
if(@(Get-Content $log).Count-ne2){throw 'Changed binary metadata did not invalidate cached profile'}
'PASS ten repeated probes launch once; changed binary invalidates profile'
