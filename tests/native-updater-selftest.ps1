param([Parameter(Mandatory = $true)][string]$Executable)
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('claude-updater-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root) | Out-Null
$env:CLAUDE_GUI_WORKSPACE = $root
$env:CLAUDE_GUI_TEST_MODE = '1'
$env:CLAUDE_GUI_MUTEX_SCOPE = 'native-updater-' + [guid]::NewGuid().ToString('N')
$staged = Join-Path $root 'staged.exe'
$target = Join-Path $root 'Workbench.exe'
$oldBytes = [Text.Encoding]::UTF8.GetBytes('old-version-fixture')
[IO.File]::WriteAllBytes($target, $oldBytes)
Copy-Item -LiteralPath $Executable -Destination $staged
$hash = (Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash
try {
    $invalid = Start-Process -FilePath $Executable -ArgumentList @('--apply-update', $staged, $target, ('0' * 64), '--no-launch') -WindowStyle Hidden -Wait -PassThru
    if ($invalid.ExitCode -eq 0) { throw 'Updater accepted an invalid hash' }
    if ([Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($target)) -ne 'old-version-fixture') { throw 'Invalid update modified target' }
    $validHashOnly = Start-Process -FilePath $Executable -ArgumentList @('--apply-update', $staged, $target, $hash, '--no-launch') -WindowStyle Hidden -Wait -PassThru
    if ($validHashOnly.ExitCode -eq 0) { throw 'Updater accepted hash-only helper bypass without trusted stage receipt' }
    if ([Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($target)) -ne 'old-version-fixture') { throw 'Rejected helper bypass modified target' }
    $assembly = [Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable))
    $flags = [Reflection.BindingFlags]'Static,NonPublic'
    $policy = $assembly.GetType('ClaudeCodeWorkbench.UpdateTrustPolicy', $true)
    $verify = $policy.GetMethod('VerifiedSigner', [Reflection.BindingFlags]'Static,NonPublic')
    function Assert-SignatureRejected([string]$Path, [string]$Label) {
        $rejected = $false
        try { $null = $verify.Invoke($null, [object[]]@([string]$Path)) }
        catch { if ($_.Exception.InnerException -isnot [InvalidOperationException]) { throw }; $rejected = $true }
        if (-not $rejected) { throw "$Label unexpectedly passed Authenticode verification" }
    }
    $unsigned = Join-Path $root 'unsigned.exe'
    [IO.File]::WriteAllBytes($unsigned, [Text.Encoding]::ASCII.GetBytes('MZ unsigned executable fixture'))
    Assert-SignatureRejected $unsigned 'Unsigned payload'
    $signedSystemFile = (Get-Command node -ErrorAction Stop).Source
    $validSigner = $verify.Invoke($null, [object[]]@([string]$signedSystemFile))
    if (-not $validSigner) { throw 'Embedded signed fixture did not pass WinVerifyTrust; cannot assess publisher and tamper tests' }
    $tampered = Join-Path $root 'tampered.exe'
    $bytes = [IO.File]::ReadAllBytes($signedSystemFile)
    $bytes[1024] = $bytes[1024] -bxor 1
    [IO.File]::WriteAllBytes($tampered, $bytes)
    Assert-SignatureRejected $tampered 'Tampered signed PE'
    $api = $assembly.GetType('ClaudeCodeWorkbench.WorkbenchApi', $true)
    $verifyPinned = $api.GetMethod('VerifySignedExecutable', [Reflection.BindingFlags]'Static,NonPublic')
    if ($verifyPinned.Invoke($null, [object[]]@([string]$signedSystemFile, $null))) { throw 'Empty publisher trust accepted arbitrary Microsoft executable' }
    $wrongPin = [Newtonsoft.Json.Linq.JArray]::new(); $wrongPin.Add([Newtonsoft.Json.Linq.JValue]::new(('0' * 40)))
    if ($verifyPinned.Invoke($null, [object[]]@([string]$signedSystemFile, [object]$wrongPin))) { throw 'Wrong publisher pin accepted signed executable' }
    $rightPin = [Newtonsoft.Json.Linq.JArray]::new(); $rightPin.Add([Newtonsoft.Json.Linq.JValue]::new([string]$validSigner))
    if (-not $verifyPinned.Invoke($null, [object[]]@([string]$signedSystemFile, [object]$rightPin))) { throw 'Matching valid fixture pin failed' }
    $data = Join-Path $root 'synthetic-data'; $controlled = Join-Path $data 'updates/v2'; $install = Join-Path $root 'synthetic-install'
    [IO.Directory]::CreateDirectory($controlled) | Out-Null; [IO.Directory]::CreateDirectory($install) | Out-Null
    $fileName = [IO.Path]::GetFileName($Executable); $controlledExe = Join-Path $controlled $fileName; $installExe = Join-Path $install $fileName
    Copy-Item -LiteralPath $Executable -Destination $controlledExe; Copy-Item -LiteralPath $Executable -Destination $installExe
    $assembly.GetType('ClaudeCodeWorkbench.AppPaths').GetProperty('Data').SetValue($null, $data)
    [IO.File]::WriteAllText((Join-Path $data 'update-channel.json'), '{"channel":"preview","allowUnsignedPreview":true}')
    $product = $assembly.GetType('ClaudeCodeWorkbench.EditionInfo').GetField('ProductId', [Reflection.BindingFlags]'Static,Public').GetRawConstantValue()
    [IO.File]::WriteAllText(($controlledExe + '.receipt.json'), (@{ product = $product; target = $installExe; sha256 = $hash; version = '2.0.0' } | ConvertTo-Json))
    $legacyRejected = $false
    try { $null = $policy.GetMethod('Validate', $flags).Invoke($null, [object[]]@([string]$controlledExe, [string]$installExe, [string]$hash)) }
    catch { if ($_.Exception.InnerException -isnot [InvalidOperationException]) { throw }; $legacyRejected = $_.Exception.InnerException.Message.Contains('Authenticode') }
    if (-not $legacyRejected) { throw 'Legacy unsigned preview configuration did not fail at Authenticode validation' }
    $renameSource = Join-Path $root 'locked-copy.next'; $renameTarget = Join-Path $root 'locked-target.exe'; $renameBackup = Join-Path $root 'locked-previous.exe'
    Copy-Item -LiteralPath $signedSystemFile -Destination $renameSource
    [IO.File]::WriteAllText($renameTarget, 'previous synthetic target')
    $signedHash = (Get-FileHash -LiteralPath $renameSource -Algorithm SHA256).Hash
    $assembly.GetType('ClaudeCodeWorkbench.NativeUpdater').GetMethod('ReplaceLocked', $flags).Invoke($null, [object[]]@([string]$renameSource, [string]$renameTarget, [string]$renameBackup, [string]$signedHash)) | Out-Null
    if ((Get-FileHash -LiteralPath $renameTarget -Algorithm SHA256).Hash -ne $signedHash -or [IO.File]::ReadAllText($renameBackup) -ne 'previous synthetic target') { throw 'Handle-bound atomic rename or backup failed' }
    [pscustomobject]@{ InvalidHashRejected = $true; HashOnlyHelperBypassRejected = $true; UnsignedRejected = $true; TamperedPeRejected = $true; EmptyPublisherTrustRejected = $true; WrongPublisherRejected = $true; ValidSignedFixtureVerified = $true; LegacyUnsignedPreviewRejected = $true; HandleBoundRenameAndBackup = $true; Root = $root } | Format-List
}
finally {
    Remove-Item Env:CLAUDE_GUI_WORKSPACE,Env:CLAUDE_GUI_TEST_MODE,Env:CLAUDE_GUI_MUTEX_SCOPE -ErrorAction SilentlyContinue
}
