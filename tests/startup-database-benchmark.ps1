param([Parameter(Mandatory=$true)][string]$Executable,[Parameter(Mandatory=$true)][string]$DataDirectory)
$ErrorActionPreference='Stop';$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$flags=[Reflection.BindingFlags]'Static,NonPublic';$paths=$a.GetType('ClaudeCodeWorkbench.AppPaths');$paths.GetField('<Data>k__BackingField',$flags).SetValue($null,[string]$DataDirectory)
$store=[Activator]::CreateInstance($a.GetType('ClaudeCodeWorkbench.AgentEventStore'),$true);$result=@()
foreach($method in @('Health','StartupHealth')){$timer=[Diagnostics.Stopwatch]::StartNew();$value=$store.GetType().GetMethod($method).Invoke($store,$null);$result+=@{method=$method;elapsedMs=$timer.ElapsedMilliseconds;integrity=[string]$value['integrity'];schemaVersion=[string]$value['schemaVersion']}}
if($result[1].integrity-ne'not_checked'-or$result[0].integrity-ne'ok'){throw 'Startup incorrectly claimed full integrity or full diagnostic unavailable'}
@{candidateSha256=(Get-FileHash $Executable).Hash;measurements=$result;scope='Read-only existing database metadata and explicit full integrity; no migration or cleanup'}|ConvertTo-Json -Depth 5
