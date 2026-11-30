$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$widgetRoot = Join-Path $root 'omniwidget'
$project = Join-Path $widgetRoot 'src/OmniWidget.App/OmniWidget.App.csproj'
$output = Join-Path $root 'src-tauri/omniwidget'

Push-Location -LiteralPath $widgetRoot
try {
    dotnet publish $project -c Release -r win-x64 --self-contained true -o $output
    if ($LASTEXITCODE -ne 0) { throw 'OmniWidget publish failed.' }
} finally {
    Pop-Location
}
