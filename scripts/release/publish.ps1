[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent)
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'development/dotnet-env.ps1')
& dotnet restore NIAWMS.sln --locked-mode
if($LASTEXITCODE -ne 0){throw 'Restore failed'}
& dotnet publish src/NIAWMS.Web/NIAWMS.Web.csproj -c Release --no-restore -o artifacts/publish
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
& dotnet ef migrations script --idempotent --project src/NIAWMS.Infrastructure --startup-project src/NIAWMS.Web --output artifacts/migrations.sql
if($LASTEXITCODE -ne 0){throw 'Migration script generation failed'}
Write-Output 'Published locally. This script does not deploy or apply a database migration.'
