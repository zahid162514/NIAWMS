[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$recordPath = Join-Path $root 'artifacts/quality/development-app-process.json'
if (-not (Test-Path -LiteralPath $recordPath)) { throw 'No local demo process record exists.' }
$record = Get-Content -LiteralPath $recordPath -Raw | ConvertFrom-Json
$process = Get-CimInstance Win32_Process -Filter "ProcessId=$([int]$record.ProcessId)"
if ($null -eq $process) { Write-Output 'The recorded local demo process has already stopped.'; return }
$expected = Join-Path $root 'src/NIAWMS.Web/bin/Release/net10.0/NIAWMS.Web.dll'
if ($record.Application -ne $expected -or $process.Name -ne 'dotnet.exe' -or -not $process.CommandLine.Contains($expected)) {
    throw 'The recorded process does not match this workspace application; refusing to stop it.'
}
Stop-Process -Id $record.ProcessId
Write-Output 'Stopped this workspace local development app.'
