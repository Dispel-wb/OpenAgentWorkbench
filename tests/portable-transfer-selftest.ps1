param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$type=$assembly.GetType('ClaudeCodeWorkbench.PortableTransfer',$true)
$paths=$assembly.GetType('ClaudeCodeWorkbench.AppPaths',$true)
$root=Join-Path ([IO.Path]::GetTempPath()) ('portable-transfer-'+[guid]::NewGuid().ToString('N'))
$source=Join-Path $root 'source';$data=Join-Path $source '.claude-gui-v2';$target=Join-Path $root 'restored'
$cli=Join-Path $root 'AgentCli';$shared=Join-Path $root 'AgentShared'
foreach($directory in @($data,(Join-Path $data 'messages'),(Join-Path $source 'node_modules'),(Join-Path $source '.git'),$cli,$shared)){[IO.Directory]::CreateDirectory($directory)|Out-Null}
$paths.GetProperty('Workspace').SetValue($null,$source);$paths.GetProperty('Data').SetValue($null,$data)
$paths.GetProperty('Messages').SetValue($null,(Join-Path $data 'messages'));$paths.GetProperty('Runs').SetValue($null,(Join-Path $data 'runs'))
$paths.GetProperty('CliWorkspaces').SetValue($null,$cli);$paths.GetProperty('SharedLibrary').SetValue($null,$shared)
[IO.File]::WriteAllText((Join-Path $source 'payload.txt'),'binary-safe 中文 payload')
[IO.File]::WriteAllText((Join-Path $source 'node_modules/omit.txt'),'dependency')
[IO.File]::WriteAllText((Join-Path $source '.git/omit.txt'),'git')
[IO.File]::WriteAllText((Join-Path $cli 'task.txt'),'managed task output')
[IO.File]::WriteAllText((Join-Path $shared 'SKILL.md'),'shared skill')
$skill=Join-Path $shared 'skills/demo';[IO.Directory]::CreateDirectory($skill)|Out-Null
[IO.File]::WriteAllText((Join-Path $skill 'SKILL.md'),'safe synthetic skill')
$trust=$assembly.GetType('ClaudeCodeWorkbench.ExtensionTrustPolicy',$true)
$digest=$trust.GetMethod('ContentDigest').Invoke($null,[object[]]@('skill',[string]$skill))
[IO.File]::WriteAllText((Join-Path $skill '.workbench-package.json'),('{"signatureStatus":"trusted-local","installedContentSha256":"'+$digest+'"}'))
$clipboard=Join-Path $data 'clipboard';[IO.Directory]::CreateDirectory($clipboard)|Out-Null
$userJson='{"workspace":"user-owned field","token":"user-owned field","enabled":true}'
[IO.File]::WriteAllText((Join-Path $clipboard 'original.json'),$userJson)
$settings=@{workspace=$source;cliRoot=$cli;sharedRoot=$shared;claudeExecutable='C:\old\cli.exe';tokenEncrypted='DPAPI-do-not-transfer';apiKey='do-not-transfer';frequency='daily';enabled=$true;text=@{enabled=$true};maxConcurrentWorkers=4}|ConvertTo-Json
[IO.File]::WriteAllText((Join-Path $data 'settings.json'),$settings)
[IO.File]::WriteAllText((Join-Path $data 'host-auth.json'),'never-transfer')
$sessionId=[guid]::NewGuid().ToString();$oldCore=[guid]::NewGuid().ToString()
[IO.File]::WriteAllText((Join-Path $data 'sessions.json'),(@(@{id=$sessionId;claudeSessionId=$oldCore;started=$true;queue=@(@{state='queued'})})|ConvertTo-Json -AsArray -Depth 5))
$message=@(@{id='fixture';role='user';streaming=$true;text=('Keep prompt verbatim '+$source);workspace=$source;attachments=@((Join-Path $cli 'task.txt'))})|ConvertTo-Json -AsArray
[IO.File]::WriteAllText((Join-Path $data ('messages/'+$sessionId+'.json')),$message)
$rules=[Newtonsoft.Json.Linq.JObject]::Parse('{"auditHistory":false}')
$zip=Join-Path $root 'transfer.zip'
$exported=$type.GetMethod('Export',$flags).Invoke($null,[object[]]@([string]$zip,$rules,$null))
if(-not[IO.File]::Exists($zip)-or-not[bool]$exported['saved']){throw 'ZIP export failed'}
$null=$type.GetMethod('Verify',$flags).Invoke($null,[object[]]@([string]$zip))
$result=$type.GetMethod('Import',$flags).Invoke($null,[object[]]@([string]$zip,[string]$target))
if(-not[IO.File]::Exists((Join-Path $target '.portable-cli/task.txt'))-or-not[IO.File]::Exists((Join-Path $target '.portable-shared/SKILL.md'))){throw 'Managed roots were not bundled'}
if([IO.File]::Exists((Join-Path $target 'node_modules/omit.txt'))-or[IO.File]::Exists((Join-Path $target '.git/omit.txt'))-or[IO.File]::Exists((Join-Path $target '.claude-gui-v2/host-auth.json'))){throw 'Excluded data was transferred'}
$restored=Get-Content (Join-Path $target '.claude-gui-v2/settings.json') -Raw|ConvertFrom-Json
if($restored.tokenEncrypted-or$restored.apiKey-or$restored.claudeExecutable-or$restored.enabled){throw 'Machine credentials or execution capability transferred'}
if(-not$restored.text.enabled){throw 'Provider text capability was incorrectly disabled'}
if([IO.File]::ReadAllText((Join-Path $target '.claude-gui-v2/clipboard/original.json'))-ne$userJson){throw 'User JSON attachment was rewritten'}
$importedTrust=$trust.GetMethod('AssessSkill').Invoke($null,[object[]]@([string](Join-Path $target '.portable-shared/skills/demo'),'shared'))
if([bool]$importedTrust['active']-or[string]$importedTrust['signatureStatus']-ne'imported-untrusted'){throw 'ZIP import inherited executable extension trust'}
if($restored.workspace-ne$target-or$restored.cliRoot-ne(Join-Path $target '.portable-cli')-or$restored.sharedRoot-ne(Join-Path $target '.portable-shared')){throw 'Managed root references were not remapped'}
$restoredMessage=Get-Content (Join-Path $target ('.claude-gui-v2/messages/'+$sessionId+'.json')) -Raw|ConvertFrom-Json
if($restoredMessage[0].text-ne('Keep prompt verbatim '+$source)-or$restoredMessage[0].attachments[0]-ne(Join-Path $target '.portable-cli/task.txt')){throw 'Prompt changed or attachment path failed to relocate'}
$restoredSessions=Get-Content (Join-Path $target '.claude-gui-v2/sessions.json') -Raw|ConvertFrom-Json
if($restoredSessions[0].started-or-not$restoredSessions[0].needsContextReplay-or$restoredSessions[0].claudeSessionId-eq$oldCore-or$restoredSessions[0].queue.Count-ne0-or$restoredMessage[0].streaming){throw 'Portable history did not detach machine-specific runtime state'}
if((Get-FileHash (Join-Path $source 'payload.txt')).Hash-ne(Get-FileHash (Join-Path $target 'payload.txt')).Hash){throw 'Payload changed'}
if((Get-Content (Join-Path $data 'settings.json') -Raw)-notmatch'DPAPI-do-not-transfer'){throw 'Export altered source credentials'}
function Assert-Rejected([string]$Path,[string]$Label){$rejected=$false;try{$null=$type.GetMethod('Verify',$flags).Invoke($null,[object[]]@([string]$Path))}catch{$rejected=$true};if(-not$rejected){throw("Unsafe ZIP accepted: "+$Label)}}
$tampered=Join-Path $root 'tampered.zip';Copy-Item -LiteralPath $zip -Destination $tampered
$archive=[IO.Compression.ZipFile]::Open($tampered,[IO.Compression.ZipArchiveMode]::Update)
try{$entry=$archive.GetEntry('workspace/payload.txt');$entry.Delete();$writer=[IO.StreamWriter]::new($archive.CreateEntry('workspace/payload.txt').Open());try{$writer.Write('tampered')}finally{$writer.Dispose()}}finally{$archive.Dispose()}
Assert-Rejected $tampered 'hash mismatch'
foreach($badName in @('workspace/../escape.txt','workspace/C:/escape.txt','workspace/CON.txt','workspace/a\b.txt','workspace/a./b.txt')){
 $badZip=Join-Path $root ([guid]::NewGuid().ToString('N')+'.zip');$archive=[IO.Compression.ZipFile]::Open($badZip,[IO.Compression.ZipArchiveMode]::Create)
 try{$writer=[IO.StreamWriter]::new($archive.CreateEntry($badName).Open());try{$writer.Write('bad')}finally{$writer.Dispose()}}finally{$archive.Dispose()}
 Assert-Rejected $badZip $badName
}
$duplicate=Join-Path $root 'duplicate.zip';Copy-Item -LiteralPath $zip -Destination $duplicate
$archive=[IO.Compression.ZipFile]::Open($duplicate,[IO.Compression.ZipArchiveMode]::Update)
try{$writer=[IO.StreamWriter]::new($archive.CreateEntry('workspace/PAYLOAD.txt').Open());try{$writer.Write('duplicate')}finally{$writer.Dispose()}}finally{$archive.Dispose()}
Assert-Rejected $duplicate 'case insensitive collision'
$before=(Get-FileHash (Join-Path $target 'payload.txt')).Hash;$rejected=$false
try{$null=$type.GetMethod('Import',$flags).Invoke($null,[object[]]@([string]$zip,[string]$target))}catch{$rejected=$true}
if(-not$rejected-or(Get-FileHash (Join-Path $target 'payload.txt')).Hash-ne$before){throw 'Existing destination was overwritten'}
$customZip=Join-Path $root 'custom.zip'
$custom=[Newtonsoft.Json.Linq.JObject]::Parse('{"settings":false,"conversations":false,"workspaceFiles":false,"images":false,"auditHistory":true}')
$customResult=$type.GetMethod('Export',$flags).Invoke($null,[object[]]@([string]$customZip,$custom,$null))
if([int]$customResult['files']-ne0){throw 'Custom rules ignored'}
$store=[Activator]::CreateInstance($assembly.GetType('ClaudeCodeWorkbench.AgentEventStore',$true),$true)
$store.GetType().GetMethod('InitializeAndMigrate').Invoke($store,$null)|Out-Null
$dbType=$assembly.GetType('ClaudeCodeWorkbench.SqliteDb',$true)
$db=$dbType.GetMethod('Open').Invoke($null,[object[]]@([string](Join-Path $data 'agent-store.db')))
try{
 foreach($sql in @("INSERT INTO runs(id,state,created_at,updated_at) VALUES('portable-fixture','running','now','now')","INSERT INTO schedules(id,state,created_at,updated_at) VALUES('portable-schedule','scheduled','now','now')")){
  $args=[object[]]::new(2);$args[0]=[string]$sql;$args[1]=[object[]]@();$dbType.GetMethod('Execute').Invoke($db,$args)|Out-Null
 }
}finally{$db.Dispose()}
[IO.File]::WriteAllText((Join-Path $data 'settings.json'),'{"language":"zh-CN"}')
$translate=$assembly.GetType('ClaudeCodeWorkbench.NativeHost').GetMethod('NativeUiText',$flags)
foreach($locale in @('ar','de','en','es','fr','ja','ko','pt','ru','zh-CN','zh-TW')){
 [IO.File]::WriteAllText((Join-Path $data 'settings.json'),('{"language":"'+$locale+'"}'))
 $title=$translate.Invoke($null,[object[]]@('转出工作台数据包'))
 if([string]::IsNullOrWhiteSpace($title)-or($locale-ne'zh-CN'-and$title-eq'转出工作台数据包')){throw("Native dialog title not localized: "+$locale)}
}
[IO.File]::WriteAllText((Join-Path $data 'settings.json'),$settings)
$snapshot=[Delegate]::CreateDelegate([Action[string]],$store,$store.GetType().GetMethod('CreateConsistentSnapshot',[Reflection.BindingFlags]'Instance,NonPublic'))
$auditZip=Join-Path $root 'with-audit.zip';$auditTarget=Join-Path $root 'with-audit-restored'
$null=$type.GetMethod('Export',$flags).Invoke($null,[object[]]@([string]$auditZip,[Newtonsoft.Json.Linq.JObject]::Parse('{}'),$snapshot))
$null=$type.GetMethod('Import',$flags).Invoke($null,[object[]]@([string]$auditZip,[string]$auditTarget))
$db=$dbType.GetMethod('Open').Invoke($null,[object[]]@([string](Join-Path $auditTarget '.claude-gui-v2/agent-store.db')))
try{
 foreach($item in @(@('runs','cancelled','portable-fixture'),@('schedules','disabled','portable-schedule'))){$args=[object[]]::new(2);$args[0]='SELECT state FROM '+$item[0]+' WHERE id=?1';$args[1]=[object[]]@($item[2]);$value=$dbType.GetMethod('ScalarString').Invoke($db,$args);if($value-ne$item[1]){throw 'Restored execution was not disabled'}}
}finally{$db.Dispose()}
[pscustomobject]@{PortableZip='PASS';NativeDialogMethods=($null-ne$assembly.GetType('ClaudeCodeWorkbench.NativeHost').GetMethod('SelectTransferZipAsync'));ManagedRoots='PASS';CredentialsExcluded='PASS';SourcePreserved='PASS';PathMapping='PASS';PromptPreserved='PASS';TamperRejected='PASS';TraversalCases=5;CaseCollisionRejected='PASS';ExistingTargetProtected='PASS';CustomRules='PASS';DatabaseSnapshot='PASS';RestoredExecutionDisabled='PASS';Root=$root}|ConvertTo-Json -Compress
