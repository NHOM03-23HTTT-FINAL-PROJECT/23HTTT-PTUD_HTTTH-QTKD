$ErrorActionPreference = 'Stop'
function Assert-Startup([bool]$Condition, [string]$Case) { if (-not $Condition) { throw "FAILED: $Case" } }
$launcher = Join-Path $PSScriptRoot '../Start-Api.ps1'
$root = Join-Path ([IO.Path]::GetTempPath()) ('qtkd-start-tests-' + [Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root) | Out-Null
$apiFile = Join-Path $root 'api.env'
$dbFile = Join-Path $root 'db.env'
[IO.File]::WriteAllLines($apiFile, @('Jwt__SigningKey=TEST_ONLY_KEY_WITH_MORE_THAN_32_BYTES_2026', 'ConnectionStrings__Identity=Host=synthetic.invalid;Database=test', 'Signing__PublicBaseUrl=https://sign.example.test', 'SigningMail__Password=synthetic-mail-password', 'UNSUPPORTED_TEST_SETTING=must-not-export'))
[IO.File]::WriteAllText($dbFile, 'DIRECT_URL=must-not-be-used')
$names = @('Jwt__SigningKey', 'ConnectionStrings__Identity', 'Signing__PublicBaseUrl', 'SigningMail__Password', 'UNSUPPORTED_TEST_SETTING')
$before = @{}
foreach ($name in $names) { $before[$name] = [Environment]::GetEnvironmentVariable($name, 'Process'); [Environment]::SetEnvironmentVariable($name, $null, 'Process') }
$global:qtkdStartupTestCalls = [Collections.Generic.List[object]]::new()
$global:qtkdStartupTestFailure = ''
function dotnet {
    $call = [string[]]$args
    $global:qtkdStartupTestCalls.Add($call)
    Assert-Startup ($env:ConnectionStrings__Identity -eq 'Host=synthetic.invalid;Database=test') 'child receives resolved API connection'
    Assert-Startup ($env:Signing__PublicBaseUrl -eq 'https://sign.example.test' -and $env:SigningMail__Password -eq 'synthetic-mail-password') 'supported signing dotenv settings reach child process'
    Assert-Startup ([string]::IsNullOrEmpty($env:UNSUPPORTED_TEST_SETTING)) 'unrelated dotenv variables are not exported'
    $global:LASTEXITCODE = 0
    if ($global:qtkdStartupTestFailure -and $call -contains $global:qtkdStartupTestFailure) { $global:LASTEXITCODE = 2 }
}
try {
    & $launcher -ApiEnvFile $apiFile -DatabaseEnvFile $dbFile -ValidateOnly | Out-Null
    Assert-Startup ($global:qtkdStartupTestCalls.Count -eq 0) 'ValidateOnly never launches DB tool or API'

    & $launcher -ApiEnvFile $apiFile -DatabaseEnvFile $dbFile -NoBuild
    Assert-Startup ($global:qtkdStartupTestCalls.Count -eq 2 -and $global:qtkdStartupTestCalls[0] -contains 'check') 'normal startup checks schema before API'
    Assert-Startup ($global:qtkdStartupTestCalls[0] -contains '--api-connection' -and $global:qtkdStartupTestCalls[0] -contains $dbFile) 'schema check uses resolved API target and explicit env path'
    Assert-Startup ($global:qtkdStartupTestCalls[1] -contains '--no-build') 'NoBuild applies to API'
    Assert-Startup ([string]::IsNullOrEmpty([Environment]::GetEnvironmentVariable('ConnectionStrings__Identity', 'Process'))) 'environment restored on success'
    Assert-Startup ([string]::IsNullOrEmpty($env:SigningMail__Password) -and [string]::IsNullOrEmpty($env:Signing__PublicBaseUrl)) 'signing settings restored on success'

    $global:qtkdStartupTestCalls.Clear(); $global:qtkdStartupTestFailure = 'check'; $failed = $false
    try { & $launcher -ApiEnvFile $apiFile -DatabaseEnvFile $dbFile } catch { $failed = $true }
    Assert-Startup ($failed -and $global:qtkdStartupTestCalls.Count -eq 1) 'pending schema blocks API, does not migrate automatically'
    Assert-Startup ([string]::IsNullOrEmpty([Environment]::GetEnvironmentVariable('ConnectionStrings__Identity', 'Process'))) 'environment restored on failed check'

    $global:qtkdStartupTestCalls.Clear(); $global:qtkdStartupTestFailure = ''
    & $launcher -ApiEnvFile $apiFile -DatabaseEnvFile $dbFile -Migrate
    Assert-Startup ($global:qtkdStartupTestCalls.Count -eq 3 -and $global:qtkdStartupTestCalls[0] -contains 'migrate' -and $global:qtkdStartupTestCalls[1] -contains 'check' -and $global:qtkdStartupTestCalls[2] -contains 'src/QTKD.Api') 'explicit migration completes and is checked before API'

    $global:qtkdStartupTestCalls.Clear(); $global:qtkdStartupTestFailure = 'migrate'; $failed = $false
    try { & $launcher -ApiEnvFile $apiFile -DatabaseEnvFile $dbFile -Migrate } catch { $failed = $true }
    Assert-Startup ($failed -and $global:qtkdStartupTestCalls.Count -eq 1) 'failed migration never starts API'
    'PASS: startup ordering, read-only default, explicit migration, fail-closed, resolved connection and environment cleanup. No real dotnet or DB calls.'
} finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $before[$name], 'Process') }
    Remove-Item Function:dotnet
    Remove-Variable qtkdStartupTestCalls, qtkdStartupTestFailure -Scope Global
    Remove-Item -LiteralPath $apiFile, $dbFile -Force
    [IO.Directory]::Delete($root)
}
