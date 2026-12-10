param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$api=$a.GetType('ClaudeCodeWorkbench.ApiServer',$true)
$pathMethod=$api.GetMethod('ClaudeTranscriptPath',$flags)
$worker=$a.GetType('ClaudeCodeWorkbench.NativeWorkerHandle',$true)
$arguments=$worker.GetMethod('BuildClaudeArguments',$flags)
$id=[guid]::NewGuid().ToString()
foreach($workspace in @('D:\work\中文_任务-é','C:\Users\tester\My Project')) {
 $actual=$pathMethod.Invoke($null,[object[]]@($workspace,$id))
 $expected=[regex]::Replace([IO.Path]::GetFullPath($workspace),'[^a-zA-Z0-9]','-')
 if((Split-Path (Split-Path $actual -Parent) -Leaf)-cne$expected){throw 'CLI transcript directory encoding mismatch'}
}
foreach($version in @('2.1.304','2.0.77')) {
 for($turn=0;$turn-lt6;$turn++) {
  $request=[Newtonsoft.Json.Linq.JObject]::Parse('{"permissionMode":"readonly"}')
  $request['sessionId']=[Newtonsoft.Json.Linq.JValue]::new($id)
  $request['claudeCliVersion']=[Newtonsoft.Json.Linq.JValue]::new($version)
  $request['resume']=[Newtonsoft.Json.Linq.JValue]::new(($turn-gt0))
  $result=$arguments.Invoke($null,[object[]]@(,$request))
  if($turn-eq0){if(-not$result.Contains('--session-id')-or$result.Contains('--resume')){throw 'First turn must create'}}
  elseif(-not$result.Contains('--resume')-or$result.Contains('--session-id')){throw 'Following turn must resume'}
 }
}
'PASS Unicode/accent/underscore/space paths; modern and legacy CLI six-turn launch arguments'
