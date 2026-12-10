[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][ValidatePattern('^Niawms_Development(?:_[A-Za-z0-9_]+)?$')][string]$Database,
    [Parameter(Mandatory)][string]$MigrationScript,
    [Parameter(Mandatory)][ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$MigrationSha256,
    [switch]$TrustLocalCertificate
)
$ErrorActionPreference = 'Stop'
$localServers = @('.\SQLEXPRESS', 'localhost\SQLEXPRESS', "$env:COMPUTERNAME\SQLEXPRESS")
if ($Server -notin $localServers) { throw 'Only the explicitly named local SQL Express instance is supported.' }
if ($Database.Length -gt 100) { throw 'Database name is too long.' }
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { throw 'Install the SQL Server sqlcmd client.' }
$migration = (Resolve-Path -LiteralPath $MigrationScript).Path
if ((Get-FileHash -LiteralPath $migration -Algorithm SHA256).Hash -ine $MigrationSha256) {
    throw 'Migration SHA-256 does not match the reviewed script.'
}
$sqlArguments = @('-S', $Server, '-E', '-N', '-I', '-b', '-l', '15')
if ($TrustLocalCertificate) { $sqlArguments += '-C' }
function Invoke-Sql {
    param([string[]]$Arguments)
    & sqlcmd @sqlArguments @Arguments
    if ($LASTEXITCODE -ne 0) { throw 'Local SQL initialization failed; retain the database and inspect the error before retrying.' }
}
# The name is allowlisted above. Never update/reset an existing database.
Invoke-Sql -Arguments @('-d', 'master', '-Q', "IF DB_ID(N'$Database') IS NOT NULL THROW 51000, 'Target already exists; initialization refuses to change it.', 1; CREATE DATABASE [$Database];")
Invoke-Sql -Arguments @('-d', $Database, '-x', '-i', $migration)
$permissions = Join-Path $PSScriptRoot 'runtime-permissions.sql'
Invoke-Sql -Arguments @('-d', $Database, '-i', $permissions, '-v', "TargetDatabase=$Database")
Invoke-Sql -Arguments @('-d', $Database, '-Q', 'SET NOCOUNT ON; SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId; SELECT COUNT(*) AS ApplicationUsers FROM dbo.AspNetUsers;')
Write-Output "Created $Database on $Server with the reviewed migrations and niawms_runtime role. No login, application account, stock, or live deployment was created."
