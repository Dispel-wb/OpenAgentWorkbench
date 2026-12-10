param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable))
$assembly.GetType('ClaudeCodeWorkbench.Bootstrap').GetMethod('InstallAssemblyResolver').Invoke($null,@())|Out-Null
$method=$assembly.GetType('ClaudeCodeWorkbench.ApiServer').GetMethod('NormalizeSettings',[Reflection.BindingFlags]'Static,NonPublic')
$old=[Newtonsoft.Json.Linq.JObject]::Parse('{"workerHarness":"api","imageModel":"legacy-selected-model","imageLimit":4}')
$parameters=[object[]]::new(1);$parameters[0]=$old;$normalized=$method.Invoke($null,$parameters)
if([string]$normalized['imageModel']-ne'disabled'-or[int]$normalized['imageLimit']-ne1-or[int]$normalized['workflowImageConsentVersion']-ne1){throw 'Legacy studio selection became an API-tool grant'}
$explicit=[Newtonsoft.Json.Linq.JObject]::Parse('{"workerHarness":"api","imageModel":"explicit-model","imageLimit":2,"workflowImageConsentVersion":1}')
$parameters[0]=$explicit;$retained=$method.Invoke($null,$parameters)
if([string]$retained['imageModel']-ne'explicit-model'-or[int]$retained['imageLimit']-ne2){throw 'Explicit new image choice was discarded'}
Write-Output 'PASS legacy image choice migrates OFF; explicit workflow-image consent is retained'
