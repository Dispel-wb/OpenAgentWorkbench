$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$ci = Get-Content -LiteralPath (Join-Path $root '.github/workflows/ci.yml') -Raw
$recent = @('final-output-contract-selftest','message-origin-ui-selftest','remediation-ui-selftest','language-settings-selftest')
foreach ($name in $recent) {
    if (-not $ci.Contains("'$name'") -or -not (Test-Path -LiteralPath (Join-Path $PSScriptRoot ($name + '.js')))) { throw "Headless UI regression missing: $name" }
}
foreach ($name in @('session-lifecycle-selftest','final-output-provenance-selftest','transcript-role-selftest','core-continuation-selftest','core-continuation-integration','probe-cache-selftest')) {
    if (-not $ci.Contains($name + '.ps1') -or -not (Test-Path -LiteralPath (Join-Path $PSScriptRoot ($name + '.ps1')))) { throw "Headless native regression missing: $name" }
}
$release = Get-Content -LiteralPath (Join-Path $root '.github/workflows/release.yml') -Raw
if ($release.IndexOf('Require stable release evidence for the exact binary') -lt 0 -or $release.IndexOf('Require stable release evidence for the exact binary') -gt $release.IndexOf('Package release')) { throw 'Stable evidence must gate packaging' }
if (-not $release.Contains('require-v1-readiness.ps1')) { throw 'Stable evidence gate removed' }
# Syntax-parse embedded PowerShell without executing workflow steps, credentials or publication.
$blocks = 0
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root '.github/workflows') -Filter '*.yml' -File) {
    $lines = @(Get-Content -LiteralPath $file.FullName)
    for ($index = 0; $index -lt $lines.Count; $index++) {
        if ($lines[$index] -notmatch '^(\s*)run:\s*\|\s*$') { continue }
        $indent = $Matches[1].Length; $script = [Collections.Generic.List[string]]::new()
        for ($next = $index + 1; $next -lt $lines.Count; $next++) {
            if ($lines[$next].Trim().Length -gt 0 -and ($lines[$next].Length - $lines[$next].TrimStart().Length) -le $indent) { break }
            $script.Add($lines[$next].TrimStart())
        }
        $tokens = $null; $errors = $null
        $expanded = [regex]::Replace(($script -join "`n"), '\$\{\{[\s\S]*?\}\}', 'workflow_fixture')
        $null = [Management.Automation.Language.Parser]::ParseInput($expanded, [ref]$tokens, [ref]$errors)
        if ($errors.Count) { throw "Invalid workflow PowerShell in $($file.Name): $($errors.Message -join '; ')" }
        $blocks++
    }
}
[pscustomobject]@{WorkflowWiring='PASS';RecentUiContracts=$recent.Count;PowerShellBlocks=$blocks;RemoteCiExecuted=$false}|ConvertTo-Json -Compress
