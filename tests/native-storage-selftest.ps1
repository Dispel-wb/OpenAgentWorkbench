param([Parameter(Mandatory = $true)][string]$Executable)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable))
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$policy = $assembly.GetType('ClaudeCodeWorkbench.StoragePolicy', $true)
$api = $assembly.GetType('ClaudeCodeWorkbench.ApiServer', $true)
$normalize = $api.GetMethod('NormalizeSettings', $flags)
$settings = $normalize.Invoke($null, [object[]](,[Newtonsoft.Json.Linq.JObject]::Parse('{}')))
if ([int]$settings['schemaVersion'] -ne 1 -or [int]$settings['maxConcurrentWorkers'] -ne 4) { throw 'Legacy settings defaults were not normalized' }
foreach ($invalid in @('{"schemaVersion":2}', '{"maxConcurrentWorkers":0}', '{"maxConcurrentWorkers":17}', '{"maxConcurrentWorkers":1.5}')) {
    $rejected = $false
    try { $null = $normalize.Invoke($null, [object[]](,[Newtonsoft.Json.Linq.JObject]::Parse($invalid))) }
    catch { if ($_.Exception.InnerException -isnot [ArgumentException]) { throw }; $rejected = $true }
    if (-not $rejected) { throw "Invalid settings accepted: $invalid" }
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('workbench-storage-' + [Guid]::NewGuid().ToString('N'))
$source = Join-Path $root 'source'; $target = Join-Path $root 'target'; $data = Join-Path $source '.claude-gui-v2'
[IO.Directory]::CreateDirectory($data) | Out-Null
$resolver = $policy.GetMethod('ResolveLocation', $flags)
$fallback = Join-Path $root 'fallback'
$unavailableDrive = @('Z','Y','X','W','V','U') | Where-Object { -not [IO.Directory]::Exists(($_ + ':\')) } | Select-Object -First 1
if (-not $unavailableDrive) { throw 'No absent synthetic drive available for fallback test' }
$resolved = $resolver.Invoke($null, [object[]]@('', ($unavailableDrive + ':\missing-data'), [string]$source, [string]$fallback))
if ($resolved -ne $fallback) { throw 'Missing configured drive did not fall back to user root' }
$resolvedLegacy = $resolver.Invoke($null, [object[]]@('', '', [string]$source, [string]$fallback))
if ($resolvedLegacy -ne $source) { throw 'Existing legacy data was silently abandoned' }
$resolvedExplicit = $resolver.Invoke($null, [object[]]@([string]$fallback, '', [string]$source, [string]$target))
if ($resolvedExplicit -ne $fallback) { throw 'Explicit environment compatibility changed' }
[IO.Directory]::CreateDirectory((Join-Path $source 'empty-folder')) | Out-Null
[IO.File]::WriteAllText((Join-Path $data 'settings.json'), '{"schemaVersion":1}')
$metadata = [Newtonsoft.Json.Linq.JObject]::Parse('{"workspace":"","prompt":""}')
$metadata['workspace'] = [Newtonsoft.Json.Linq.JValue]::new([string]$source); $metadata['prompt'] = [Newtonsoft.Json.Linq.JValue]::new('Keep this prompt verbatim: ' + $source)
[IO.File]::WriteAllText((Join-Path $data 'request.json'), $metadata.ToString())
[IO.File]::WriteAllBytes((Join-Path $source 'payload.bin'), [byte[]](0..255))
$paths = $assembly.GetType('ClaudeCodeWorkbench.AppPaths', $true)
$paths.GetProperty('Data').SetValue($null, $data)
$paths.GetProperty('Workspace').SetValue($null,$source)
$unavailableConfig=[Newtonsoft.Json.Linq.JObject]::Parse('{"workspace":"Z:\\unavailable-drive\\old-data"}')
$statusMethod=$policy.GetMethod('StatusFor',$flags)
$pending=$policy.GetField('PendingRestart',$flags)
$pending.SetValue($null,$false)
if([bool]($statusMethod.Invoke($null,[object[]]@(,$unavailableConfig)))['restartRequired']){throw 'Unavailable configured drive disabled migration controls as pending restart'}
$pending.SetValue($null,$true)
if(-not[bool]($statusMethod.Invoke($null,[object[]]@(,$unavailableConfig)))['restartRequired']){throw 'Committed folder selection did not require restart'}
$pending.SetValue($null,$false)
$store = [Activator]::CreateInstance($assembly.GetType('ClaudeCodeWorkbench.AgentEventStore', $true), $true)
$store.GetType().GetMethod('InitializeAndMigrate').Invoke($store, $null) | Out-Null
$store.GetType().GetMethod('UpsertTask').Invoke($store, [object[]]@('synthetic-task', [string]$source, 'Preserve task title', 'completed', $false, [string]$metadata.ToString())) | Out-Null
$snapshotMethod = $store.GetType().GetMethod('CreateConsistentSnapshot', [Reflection.BindingFlags]'Instance,NonPublic')
$snapshot = [Delegate]::CreateDelegate([Action[string]], $store, $snapshotMethod)
$copy = $policy.GetMethod('CopySnapshot', $flags)
$clipboard=Join-Path $data 'clipboard';[IO.Directory]::CreateDirectory($clipboard)|Out-Null
$userJson='{"workspace":"user document field","enabled":true,"token":"user document field"}'
[IO.File]::WriteAllText((Join-Path $clipboard 'original.json'),$userJson)
$browserCache=Join-Path $data 'native-webview-profile';[IO.Directory]::CreateDirectory($browserCache)|Out-Null
$lockedCache=[IO.File]::Open((Join-Path $browserCache 'locked-cache'),[IO.FileMode]::Create,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try{$result = $copy.Invoke($null, [object[]]@([string]$source, [string]$target, $snapshot))}finally{$lockedCache.Dispose()}
if([IO.Directory]::Exists((Join-Path $target '.claude-gui-v2/native-webview-profile'))){throw 'Live browser cache was migrated'}
if([IO.File]::ReadAllText((Join-Path $target '.claude-gui-v2/clipboard/original.json'))-ne$userJson){throw 'User JSON attachment was rewritten'}
if (-not [IO.File]::Exists((Join-Path $data 'agent-store.db'))) { throw 'Source database disappeared' }
if (-not [IO.File]::Exists((Join-Path $target '.claude-gui-v2/agent-store.db'))) { throw 'Consistent database snapshot missing' }
$dbType = $assembly.GetType('ClaudeCodeWorkbench.SqliteDb', $true)
$copiedDb = $dbType.GetMethod('Open').Invoke($null, [object[]]@([string](Join-Path $target '.claude-gui-v2/agent-store.db')))
try {
    $queryArgs = [object[]]::new(2); $queryArgs[0] = "SELECT workspace_path,source_json FROM tasks WHERE id='synthetic-task'"; $queryArgs[1] = [object[]]@()
    $rows = $dbType.GetMethod('Query').Invoke($copiedDb, $queryArgs)
    if ($rows.Count -ne 1 -or $rows[0]['workspace_path'] -ne $target) { throw 'SQLite workspace metadata not relocated' }
    $json = [Newtonsoft.Json.Linq.JObject]::Parse($rows[0]['source_json'])
    if ([string]$json['workspace'] -ne $target -or [string]$json['prompt'] -ne ('Keep this prompt verbatim: ' + $source)) { throw 'SQLite source_json path or prompt changed incorrectly' }
} finally { $copiedDb.Dispose() }
if (-not [IO.Directory]::Exists((Join-Path $target 'empty-folder'))) { throw 'Empty directory lost during migration' }
if ((Get-FileHash (Join-Path $source 'payload.bin')).Hash -ne (Get-FileHash (Join-Path $target 'payload.bin')).Hash) { throw 'Binary payload changed' }
$copied = [Newtonsoft.Json.Linq.JObject]::Parse([IO.File]::ReadAllText((Join-Path $target '.claude-gui-v2/request.json')))
if ([string]$copied['workspace'] -ne $target -or [string]$copied['prompt'] -ne ('Keep this prompt verbatim: ' + $source)) { throw 'Metadata remapping changed prompt or failed to remap workspace' }
foreach ($badTarget in @((Join-Path $source 'nested'), $source, $root, $target)) {
    $rejected = $false
    try { $null = $copy.Invoke($null, [object[]]@([string]$source, [string]$badTarget, $snapshot)) }
    catch { if ($_.Exception.InnerException -isnot [ArgumentException]) { throw }; $rejected = $true }
    if (-not $rejected) { throw "Unsafe target accepted: $badTarget" }
}
$link = Join-Path $root 'linked-source'
New-Item -ItemType Junction -Path $link -Target $source | Out-Null
$rejected = $false
try { $null = $copy.Invoke($null, [object[]]@([string]$link, [string](Join-Path $root 'unsafe-target'), $snapshot)) }
catch { if ($_.Exception.InnerException -isnot [ArgumentException]) { throw }; $rejected = $true }
if (-not $rejected) { throw 'Junction source accepted' }
$localFallback = Join-Path $root 'synthetic-local-app-data/workspace'
$resolvedRedirected = $policy.GetMethod('ResolveLocationWithFallback', $flags).Invoke($null, [object[]]@('', '', [string](Join-Path $root 'missing-legacy'), [string]$link, [string]$localFallback))
if ($resolvedRedirected -ne $localFallback -or -not $policy.GetField('Warning', $flags).GetValue($null)) { throw 'Redirected Documents did not use local fallback with warning' }
[pscustomobject]@{ Root = $root; SyntheticSnapshot = 'PASS'; SourcePreserved = $true; BinaryHash = 'PASS'; EmptyDirectories = 'PASS'; MetadataAndPrompt = 'PASS'; UnsafePathsRejected = $true; MissingDriveFallback = 'PASS'; LegacyDataDiscovery = 'PASS'; RedirectedDocumentsFallback = 'PASS'; ExplicitEnvironment = 'PASS'; SettingsSchema = 'PASS'; RealUserConfigWritten = $false } | Format-List
