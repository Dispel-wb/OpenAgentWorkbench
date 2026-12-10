param([Parameter(Mandatory=$true)][string]$Executable,[Parameter(Mandatory=$true)][string]$RuntimeState)
$ErrorActionPreference='Stop';Add-Type -AssemblyName System.Security
$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$s=Get-Content -LiteralPath $RuntimeState -Raw|ConvertFrom-Json
$t=$a.GetType('ClaudeCodeWorkbench.HostConnection');$c=[Activator]::CreateInstance($t,$true)
$t.GetField('Url').SetValue($c,[string]("http://127.0.0.1:"+$s.port+'/'))
$t.GetField('ProtocolVersion').SetValue($c,[int]$s.protocolVersion)
$secret=[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($s.authProtected),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser));$t.GetField('Secret').SetValue($c,[string]$secret)
$m=$a.GetType('ClaudeCodeWorkbench.Program').GetMethod('ProbeHostConnection',[Reflection.BindingFlags]'Static,NonPublic')
$times=@();for($i=0;$i-lt5;$i++){$timer=[Diagnostics.Stopwatch]::StartNew();if(-not$m.Invoke($null,[object[]]@(,$c))){throw 'Launcher probe rejected healthy existing Host'};$times+=$timer.ElapsedMilliseconds}
[pscustomobject]@{state='passed';candidateSha256=(Get-FileHash $Executable).Hash;probeCount=5;milliseconds=$times;method='Read-only launcher handshake against existing Host; no process replacement'}|ConvertTo-Json
