$ErrorActionPreference='Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent)
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'development/dotnet-env.ps1')
& dotnet run --project tools/NIAWMS.PreviewHost -c Release --launch-profile preview
if($LASTEXITCODE -ne 0){throw 'Synthetic preview failed'}
