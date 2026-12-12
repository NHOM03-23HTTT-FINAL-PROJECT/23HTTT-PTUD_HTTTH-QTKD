param([string]$ApiEnvFile, [string]$DatabaseEnvFile)
$ErrorActionPreference = 'Stop'
if (-not $ApiEnvFile) { $ApiEnvFile = Join-Path $PSScriptRoot '.env' }
if (-not $DatabaseEnvFile) { $DatabaseEnvFile = Join-Path $PSScriptRoot '../DB/.env' }
Import-Module (Join-Path $PSScriptRoot 'scripts/LocalEnvironment.psm1') -Force
$settings = Get-QtkdLocalSettings -ApiEnvFile ([IO.Path]::GetFullPath($ApiEnvFile)) -DatabaseEnvFile ([IO.Path]::GetFullPath($DatabaseEnvFile))
$previous = [Environment]::GetEnvironmentVariable('ConnectionStrings__Identity', 'Process')
try {
    [Environment]::SetEnvironmentVariable('ConnectionStrings__Identity', $settings.Connection, 'Process')
    $storageRoot = if ($settings.RuntimeEnvironment.ContainsKey('Storage__Root')) { $settings.RuntimeEnvironment['Storage__Root'] } else { Join-Path $PSScriptRoot 'src/QTKD.Api/.data/uploads' }
    & dotnet run --project (Join-Path $PSScriptRoot 'src/QTKD.DbTool') -- seed-exit-scenarios --api-connection --storage-root ([IO.Path]::GetFullPath($storageRoot)) --env ([IO.Path]::GetFullPath($DatabaseEnvFile))
    if ($LASTEXITCODE -ne 0) { throw "Seed failed (exit $LASTEXITCODE)." }
} finally {
    [Environment]::SetEnvironmentVariable('ConnectionStrings__Identity', $previous, 'Process')
}
