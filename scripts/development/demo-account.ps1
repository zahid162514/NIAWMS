[CmdletBinding()]
param([string]$UserName='demo.manager')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'dotnet-env.ps1')
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
& dotnet (Join-Path $root 'tools/NIAWMS.DevelopmentData/bin/Release/net10.0/NIAWMS.DevelopmentData.dll') --show-account $UserName
if ($LASTEXITCODE -ne 0) { throw 'Open a private interactive terminal to view the local demo account.' }
