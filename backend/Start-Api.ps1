[CmdletBinding()]
param(
    [switch]$ValidateOnly,
    [switch]$NoBuild,
    [switch]$Migrate,
    [string]$ApiEnvFile,
    [string]$DatabaseEnvFile
)
$ErrorActionPreference = 'Stop'
$scriptDir = if ($PSScriptRoot) { $PSScriptRoot } elseif ($MyInvocation.MyCommand.Path) { Split-Path -Parent $MyInvocation.MyCommand.Path } else { (Resolve-Path './backend').Path }
if (-not $ApiEnvFile) { $ApiEnvFile = Join-Path $scriptDir '.env' }
if (-not $DatabaseEnvFile) { $DatabaseEnvFile = Join-Path $scriptDir '../DB/.env' }
$ApiEnvFile = [IO.Path]::GetFullPath($ApiEnvFile)
$DatabaseEnvFile = [IO.Path]::GetFullPath($DatabaseEnvFile)
Import-Module (Join-Path $scriptDir 'scripts/LocalEnvironment.psm1') -Force
$settings = Get-QtkdLocalSettings -ApiEnvFile $ApiEnvFile -DatabaseEnvFile $DatabaseEnvFile
if ($ValidateOnly) {
    # Intentionally do not return the settings dictionary, URI, key, or connection string.
    [pscustomobject]@{ ConfigurationValid = $true; DatabaseSource = $settings.Source; ApiUrl = 'https://localhost:7156'; NetworkConnectionChecked = $false }
    return
}
$names = @('Jwt__SigningKey', 'ConnectionStrings__Identity') + @($settings.RuntimeEnvironment.Keys)
$before = @{}
foreach ($name in $names) { $before[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
try {
    [Environment]::SetEnvironmentVariable('Jwt__SigningKey', $settings.Jwt, 'Process')
    [Environment]::SetEnvironmentVariable('ConnectionStrings__Identity', $settings.Connection, 'Process')
    foreach ($name in $settings.RuntimeEnvironment.Keys) { [Environment]::SetEnvironmentVariable($name, $settings.RuntimeEnvironment[$name], 'Process') }
    Push-Location -LiteralPath $scriptDir
    try {
        # Use the API's resolved connection, including overrides and CA, rather than a second DB URL.
        # DbTool retains the adoption safeguard and EF migration history; never seed on startup.
        if ($Migrate) {
            Write-Host 'Applying pending EF Core migrations to the configured API database...'
            & dotnet run --project src/QTKD.DbTool -- migrate --api-connection --env $DatabaseEnvFile
            if ($LASTEXITCODE -ne 0) { throw "Database migration failed (exit $LASTEXITCODE). API was not started." }
        }
        Write-Host 'Checking API database migrations...'
        & dotnet run --project src/QTKD.DbTool -- check --api-connection --env $DatabaseEnvFile
        if ($LASTEXITCODE -ne 0) { throw "Database schema check failed (exit $LASTEXITCODE). API was not started. Resolve the reported issue or use -Migrate for pending migrations." }
        $arguments = @('run', '--project', 'src/QTKD.Api', '--launch-profile', 'https')
        if ($NoBuild) { $arguments += '--no-build' }
        & dotnet @arguments
        if ($LASTEXITCODE -ne 0) { throw "API process exited with code $LASTEXITCODE. Check restore/build output above." }
    } finally { Pop-Location }
} finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $before[$name], 'Process') }
}
