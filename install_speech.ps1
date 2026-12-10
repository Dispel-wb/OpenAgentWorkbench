param([Parameter(Mandatory=$true)][string]$InstallRoot,[string]$ModelCache='')
$ErrorActionPreference='Stop'
$source=Join-Path $PSScriptRoot 'runtimes/speech'
$target=Join-Path ([IO.Path]::GetFullPath($InstallRoot)) 'runtimes/speech'
New-Item -ItemType Directory -Force "$target/models"|Out-Null
foreach($name in @('package.json','package-lock.json','transcribe.cjs')){Copy-Item -LiteralPath (Join-Path $source $name) -Destination $target -Force}
$node=(Get-Command node.exe -ErrorAction Stop).Source
Copy-Item -LiteralPath $node -Destination (Join-Path $target 'node.exe') -Force
& npm.cmd ci --prefix $target --omit=dev --ignore-scripts --no-audit --no-fund
if($LASTEXITCODE -ne 0){throw 'Local speech runtime installation failed'}
$origin='https://huggingface.co/csukuangfj/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17/resolve/2365baeacb507f821a0c8120fcee3d484dba7a07'
$files=@(
 @{name='model.int8.onnx';hash='C71F0CE00BEC95B07744E116345E33D8CBBE08CEF896382CF907BF4B51A2CD51'},
 @{name='tokens.txt';hash='F449EB28DC567533D7FA59BE34E2ABCA8784F771850C78A47FB731A31429A1DC'}
)
foreach($file in $files){
 $dest=Join-Path "$target/models" $file.name
 if((Test-Path $dest)-and(Get-FileHash $dest).Hash-eq$file.hash){continue}
 $cached=if($ModelCache){Join-Path $ModelCache $file.name}else{''}
 if($cached-and(Test-Path $cached)-and(Get-FileHash $cached).Hash-eq$file.hash){Copy-Item -LiteralPath $cached -Destination $dest}
 else{Invoke-WebRequest "$origin/$($file.name)" -OutFile "$dest.download";if((Get-FileHash "$dest.download").Hash-ne$file.hash){throw 'Speech model digest verification failed'};Move-Item -LiteralPath "$dest.download" -Destination $dest -Force}
 if((Get-FileHash $dest).Hash-ne$file.hash){throw 'Installed speech model digest mismatch'}
}
[ordered]@{runtime='sherpa-onnx-node 1.13.8';provider='SenseVoiceSmall INT8';processing='local CPU';maxSeconds=60;modelRevision='2365baeacb507f821a0c8120fcee3d484dba7a07';modelSource=$origin;verifiedFiles=$files}|ConvertTo-Json -Depth 5|Set-Content "$target/installation.json" -Encoding utf8
Write-Output 'Local speech runtime and model hashes verified.'
