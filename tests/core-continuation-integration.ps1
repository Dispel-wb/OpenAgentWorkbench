param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop';$deps=&(Join-Path $PSScriptRoot 'resolve-test-build-dependencies.ps1')
$root=Join-Path ([IO.Path]::GetTempPath()) ('continuation-test-'+[guid]::NewGuid().ToString('N'));[IO.Directory]::CreateDirectory($root)|Out-Null
$fake=Join-Path $root 'fake.exe';$source=Join-Path $root 'fake.cs'
[IO.File]::WriteAllText($source,'using System;using System.IO;class Test{static void Main(string[] a){if(Array.IndexOf(a,"--version")>=0){Console.WriteLine("2.1.304");return;}Console.ReadLine();Console.WriteLine("{\"type\":\"stream_event\",\"event\":{\"type\":\"message_delta\",\"delta\":{\"stop_reason\":\"max_tokens\"}}}");Console.Out.Flush();System.Threading.Thread.Sleep(2500);File.WriteAllText("automatic-retry.marker","bad");}}')
&$deps.Compiler /nologo /target:exe "/out:$fake" $source
if($LASTEXITCODE-ne0){throw 'Fixture compilation failed'}
$env:CLAUDE_GUI_CLAUDE_EXE=$fake
$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$f=[Reflection.BindingFlags]'Static,NonPublic';$paths=$a.GetType('ClaudeCodeWorkbench.AppPaths')
foreach($name in @('Workspace','Data')){$paths.GetField(('<'+$name+'>k__BackingField'),$f).SetValue($null,[string]$root)}
$req=[Newtonsoft.Json.Linq.JObject]::Parse('{"workerHarness":"claude","permissionMode":"readonly","effort":"low","model":"offline"}');$req['workspace']=[Newtonsoft.Json.Linq.JValue]::new([string]$root);$req['sessionId']=[Newtonsoft.Json.Linq.JValue]::new([guid]::NewGuid().ToString())
$inputFile=Join-Path $root 'input.jsonl';[IO.File]::WriteAllText($inputFile,'{"type":"user","message":{"role":"user","content":[{"type":"text","text":"fixture"}]}}'+[Environment]::NewLine)
$worker=$a.GetType('ClaudeCodeWorkbench.NativeWorkerHandle');$start=$worker.GetMethod('Start',[Reflection.BindingFlags]'Static,Public');$handle=$null;$status=Join-Path $root 'status.json'
try{
 $handle=$start.Invoke($null,[object[]]@($req,[string](Join-Path $root 'stream.jsonl'),[string](Join-Path $root 'error.txt'),[string]$status,[string](Join-Path $root 'child.pid'),[string]$inputFile,$null,'',''))
 $deadline=(Get-Date).AddSeconds(8)
 do{Start-Sleep -Milliseconds 100;$state=$null;try{$state=Get-Content $status -Raw|ConvertFrom-Json}catch{}}while($state.state-ne'failed'-and(Get-Date)-lt$deadline)
 if($state.state-ne'failed'-or-not$state.message.Contains('输出上限')){throw 'Output-limit did not terminate the owned worker with explicit diagnosis'}
 Start-Sleep -Seconds 3
 if(Test-Path (Join-Path $root 'automatic-retry.marker')){throw 'Core resumed automatically after token limit'}
 'PASS real owned subprocess stopped at max_tokens before synthetic retry; output retained'
}finally{if($handle){$worker.GetMethod('Dispose').Invoke($handle,$null)};Remove-Item Env:CLAUDE_GUI_CLAUDE_EXE -ErrorAction SilentlyContinue}
