$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot 'Jellyfin.Plugin.HanziSearch.csproj'
$version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version
$output = Join-Path $PSScriptRoot 'bin/Release/net10.0'
$distribution = Join-Path $PSScriptRoot 'dist'
$archive = Join-Path $distribution "jellyfin-hanzi-search-$version.zip"

dotnet build $project --configuration Release
if ($LASTEXITCODE -ne 0) {
    throw 'Release build failed.'
}

New-Item -ItemType Directory -Path $distribution -Force | Out-Null
$files = @(
    'Jellyfin.Plugin.HanziSearch.dll'
    'ToolGood.Words.Pinyin.dll'
    'ToolGood.Words.Pinyin.LICENSE'
) | ForEach-Object { Join-Path $output $_ }
Compress-Archive -LiteralPath $files -DestinationPath $archive -Force
Get-Item -LiteralPath $archive
