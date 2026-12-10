$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$policy = Get-Content -LiteralPath (Join-Path $root 'CODE_SIGNING_POLICY.md') -Raw
$privacy = Get-Content -LiteralPath (Join-Path $root 'PRIVACY.md') -Raw
$readme = Get-Content -LiteralPath (Join-Path $root 'README.md') -Raw
$workflow = Get-Content -LiteralPath (Join-Path $root '.github\workflows\signpath-candidate.yml') -Raw
$provenance = Get-Content -LiteralPath (Join-Path $root '.github\workflows\provenance.yml') -Raw

foreach ($required in @(
    'GitHub artifact attestation', 'Sigstore keyless bundle', 'not Authenticode signatures',
    'Microsoft Store MSIX', 'No current issuer confirmation is attached to this candidate', 'final SHA-256',
    'Every channel, including Preview', 'explicitly trusted publisher fingerprint',
    'An unsigned development build cannot use the automatic updater to install unsigned packages'
)) {
    if (-not $policy.Contains($required)) { throw "Signing policy is missing: $required" }
}
if (-not $readme.Contains('## Code signing policy') -or -not $readme.Contains('CODE_SIGNING_POLICY.md') -or -not $readme.Contains('PRIVACY.md')) { throw 'README signing/privacy links are incomplete' }
if (-not $privacy.Contains('does not include first party telemetry') -or -not $privacy.Contains('Windows DPAPI') -or -not $privacy.Contains('127.0.0.1')) { throw 'Privacy boundary is incomplete' }
foreach ($required in @(
    'workflow_dispatch:', 'permissions:', 'actions: read', 'contents: read',
    'actions/upload-artifact@ea165f8d65b6e75b540449e92b4886f43607fa02',
    'signpath/github-action-submit-signing-request@f6d04783b4569d051e0c80105fe66e82819d0092',
    'wait-for-completion: true', 'Get-AuthenticodeSignature', 'signtool', 'release-security-audit.ps1'
)) {
    if (-not $workflow.Contains($required)) { throw "Signing workflow is missing: $required" }
}
if ($workflow -match '(?im)^\s*(gh\s+release|softprops/action-gh-release|actions/create-release)') { throw 'Signing workflow must not publish a release' }
foreach ($required in @('id-token: write','attestations: write','actions/attest-build-provenance@4d101475d8b20a2381f78447822ac1eab6504dd8','cosign sign-blob','cosign verify-blob')) {
    if (-not $provenance.Contains($required)) { throw "Provenance workflow is missing: $required" }
}
if ($provenance -match '(?im)^\s*(gh\s+release|softprops/action-gh-release|actions/create-release)') { throw 'Provenance workflow must not publish a release' }
if ($workflow.Contains("Select-Object -Single") -or $workflow.Contains("FileVersion -ne '1.0.0.0'")) { throw 'Signing candidate must select exactly one artifact and derive metadata from the unsigned candidate' }
if (-not $workflow.Contains('unsigned-metadata.json') -or -not $workflow.Contains('Unexpected signed product metadata')) { throw 'Signed candidate must match the recorded unsigned product metadata' }
Write-Output 'Signing, provenance, and issuer-unconfirmed candidate workflow contracts passed'
