$candidate = Join-Path $env:LOCALAPPDATA 'Niawms\sdk'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -and (Test-Path -LiteralPath (Join-Path $candidate 'dotnet.exe'))) {
    $env:DOTNET_ROOT = $candidate
    $env:PATH = $candidate + ';' + $env:PATH
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the SDK pinned in global.json, then add dotnet to PATH.' }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
