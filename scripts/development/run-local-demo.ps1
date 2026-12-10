[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
. (Join-Path $PSScriptRoot 'dotnet-env.ps1')
$application = Join-Path $root 'src/NIAWMS.Web/bin/Release/net10.0/NIAWMS.Web.dll'
if (-not (Test-Path -LiteralPath $application)) { throw 'Run the locked Release build before launching the local demo.' }
$evidence = Join-Path $root 'artifacts/quality'
New-Item -ItemType Directory -Force $evidence | Out-Null
$processRecord = Join-Path $evidence 'development-app-process.json'
if (Get-NetTCPConnection -LocalPort 7243 -State Listen -ErrorAction SilentlyContinue) {
    throw 'Port 7243 is already in use. Check the existing local process before starting another instance.'
}
# Owner authorized this temporary operator-account exception for synthetic localhost testing.
# Do not use this launcher to host a pilot or expose the database/application to the network.
$settings = @{
    'ConnectionStrings__Niawms' = 'Server=.\SQLEXPRESS;Database=Niawms_Development;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Connect Timeout=10'
    'ASPNETCORE_ENVIRONMENT' = 'Development'
    'DOTNET_ENVIRONMENT' = 'Development'
    'ASPNETCORE_URLS' = 'https://localhost:7243;http://localhost:5243'
    'AllowedHosts' = 'localhost;127.0.0.1'
    'App__PublicBaseUrl' = 'https://localhost:7243'
}
$prior = @{}
try {
    foreach ($name in $settings.Keys) {
        $prior[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $settings[$name], 'Process')
    }
    $process = Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList @('"' + $application + '"') -WorkingDirectory (Join-Path $root 'src/NIAWMS.Web') -WindowStyle Hidden -RedirectStandardOutput (Join-Path $evidence 'development-app.stdout.log') -RedirectStandardError (Join-Path $evidence 'development-app.stderr.log') -PassThru
    [pscustomobject]@{ ProcessId=$process.Id; StartedUtc=$process.StartTime.ToUniversalTime().ToString('O'); Application=$application; Origin='https://localhost:7243'; Scope='Synthetic localhost development; owner-authorized temporary operator identity' } |
        ConvertTo-Json | Set-Content -Encoding UTF8 $processRecord
    Write-Output 'Local development app started at https://localhost:7243/Account/Login'
    Write-Output 'Use demo-account.ps1 in a private terminal to view a generated account password and current MFA code.'
}
finally {
    foreach ($name in $prior.Keys) { [Environment]::SetEnvironmentVariable($name, $prior[$name], 'Process') }
}
