[CmdletBinding()]
param([switch]$WithoutSql)
$ErrorActionPreference='Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent)
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'development/dotnet-env.ps1')
function Invoke-Dotnet {
    param([string[]]$CliArguments)
    & dotnet @CliArguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE): $($CliArguments[0])" }
}
Invoke-Dotnet -CliArguments @('tool','restore')
Invoke-Dotnet -CliArguments @('restore','NIAWMS.sln','--locked-mode')
Invoke-Dotnet -CliArguments @('build','NIAWMS.sln','-c','Release','--no-restore')
$runDirectory=Join-Path 'artifacts/test-results' ([guid]::NewGuid().ToString('N'))
$projects=@('Domain','Application','Web')
if (-not $WithoutSql) {
    if ([string]::IsNullOrWhiteSpace($env:NIAWMS_TEST_CONNECTION_STRING) -or [string]::IsNullOrWhiteSpace($env:NIAWMS_TEST_ALLOWED_SERVER)) {
        throw 'SQL verification BLOCKED: set NIAWMS_TEST_CONNECTION_STRING and NIAWMS_TEST_ALLOWED_SERVER. For explicit partial checks only, use -WithoutSql.'
    }
    $projects+='Integration'
}
foreach($project in $projects) {
    Invoke-Dotnet -CliArguments @('test',"tests/NIAWMS.$project.Tests/NIAWMS.$project.Tests.csproj",'-c','Release','--no-build','--logger',"trx;LogFileName=$project.trx",'--results-directory',$runDirectory)
}
foreach($project in $projects) {
    $report=Join-Path $runDirectory "$project.trx"
    if (-not (Test-Path -LiteralPath $report)) { throw "Missing test report: $project" }
    [xml]$xml=Get-Content -LiteralPath $report -Raw
    $counters=$xml.SelectSingleNode('//*[local-name()="Counters"]')
    if ($null -eq $counters -or [int]$counters.total -eq 0 -or [int]$counters.failed -gt 0 -or [int]$counters.notExecuted -gt 0) { throw "Incomplete or failed tests: $project" }
}
if($WithoutSql) { Write-Warning 'PARTIAL VERIFICATION ONLY: SQL integration and database-dependent acceptance gates remain unverified.' }
Write-Output "Test reports: $runDirectory"
