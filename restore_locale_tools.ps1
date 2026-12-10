param()
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $MyInvocation.MyCommand.Path
$destination=Join-Path $root '.locale-tools-js'
[IO.Directory]::CreateDirectory($destination)|Out-Null
foreach($name in @('package.json','package-lock.json')){
    Copy-Item -LiteralPath (Join-Path $root ('tools/locale/'+$name)) -Destination (Join-Path $destination $name) -Force
}
$npm=(Get-Command npm.cmd -ErrorAction Stop).Source
& $npm ci --ignore-scripts --no-audit --no-fund --prefix $destination
if($LASTEXITCODE -ne 0){throw 'Locale test dependency restore failed'}
Write-Output 'Locale test dependencies restored from the committed lockfile.'
