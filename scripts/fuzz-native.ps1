#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateRange(64, 4096)][int]$IterationsPerFormat = 128,
    [ValidateNotNullOrEmpty()][string]$SeedList = '1001,2026,7007',
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $repoRoot 'tests\NOBA.Archive.Integration.Tests\NOBA.Archive.Integration.Tests.csproj'
if (-not (Test-Path -LiteralPath $project -PathType Leaf)) {
    throw "Integration test project not found: $project"
}
$seeds = @($SeedList.Split(',') | ForEach-Object {
    $value = $_.Trim()
    $seedValue = 0
    if (-not [int]::TryParse($value, [ref]$seedValue)) {
        throw "Invalid deterministic fuzz seed: $value"
    }
    $seedValue
})
if ($seeds.Count -eq 0) { throw 'At least one deterministic fuzz seed is required.' }

if (-not $OutputPath) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $OutputPath = Join-Path $repoRoot "artifacts\native-fuzz-$stamp.txt"
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
if (Test-Path -LiteralPath $OutputPath) { throw "Refusing to overwrite fuzz report: $OutputPath" }
New-Item -ItemType Directory -Path (Split-Path -Parent $OutputPath) -Force | Out-Null

$method = 'NOBA.Archive.Integration.Tests.NativeArchiveMutationTests.Mutated_native_7z_and_rar_fixtures_fail_closed_in_isolated_processes'
$oldIterations = $env:NOBA_NATIVE_MUTATION_ITERATIONS
$oldSeed = $env:NOBA_NATIVE_MUTATION_SEED
$totalInputs = 0
try {
    foreach ($seed in $seeds) {
        $env:NOBA_NATIVE_MUTATION_ITERATIONS = [string]$IterationsPerFormat
        $env:NOBA_NATIVE_MUTATION_SEED = [string]$seed
        $header = "`n=== Native 7Z/RAR mutations: seed=$seed; iterations/format=$IterationsPerFormat ==="
        $header | Tee-Object -FilePath $OutputPath -Append
        # xUnit v3's self-executing runner uses single-dash options (unlike dotnet test's --filter).
        # Keep its summary so the report proves exactly one selected test ran for each seed.
        $result = @(& dotnet run --project $project -c $Configuration -- -method $method 2>&1)
        $exitCode = $LASTEXITCODE
        $result | Tee-Object -FilePath $OutputPath -Append
        if ($exitCode -ne 0) {
            throw "Native mutation run failed for seed $seed (exit $exitCode). See $OutputPath"
        }
        $summary = $result -join [Environment]::NewLine
        if ($summary -notmatch 'Total:\s*1,\s*Errors:\s*0,\s*Failed:\s*0,\s*Skipped:\s*0') {
            throw "Expected exactly one passing native mutation test for seed $seed. See $OutputPath"
        }
        $totalInputs += 2 * $IterationsPerFormat
    }

    $summary = "PASS: $totalInputs process-isolated native archive mutations across $($seeds.Count) seed(s); report: $OutputPath"
    $summary | Tee-Object -FilePath $OutputPath -Append
} finally {
    $env:NOBA_NATIVE_MUTATION_ITERATIONS = $oldIterations
    $env:NOBA_NATIVE_MUTATION_SEED = $oldSeed
}
