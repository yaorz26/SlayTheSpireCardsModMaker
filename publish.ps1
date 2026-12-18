[CmdletBinding()]
param(
    [switch]$RebuildTemplates,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'blank_release')
)

$ErrorActionPreference = 'Stop'
$templates = Join-Path $PSScriptRoot 'templates'
if ($RebuildTemplates) {
    if (!$env:STS2_DIR -or !(Test-Path -LiteralPath (Join-Path $env:STS2_DIR 'data_sts2_windows_x86_64/sts2.dll'))) {
        throw 'Set STS2_DIR to the directory containing SlayTheSpire2.exe.'
    }
    foreach ($name in 'CardsReader', 'CardImageDirectReplacer') {
        $project = Join-Path $PSScriptRoot "runtime/$name"
        dotnet build (Join-Path $project "$name.csproj") -c Release
        if ($LASTEXITCODE) { throw "Failed to build $name" }
        Copy-Item -LiteralPath (Join-Path $project "bin/Release/net9.0/$name.dll") -Destination $templates -Force
    }
}

# Stage only the application, templates and instructions. Never package a local
# game installation, cached card list or user's project data.
$stage = Join-Path $PSScriptRoot ("bin/release-" + [guid]::NewGuid().ToString('N'))
$bundle = Join-Path $stage 'CardImageModMaker'
$publish = Join-Path $stage 'publish'
$zip = Join-Path $OutputDirectory 'CardImageModMaker.zip'
try {
    dotnet publish (Join-Path $PSScriptRoot 'CardImageModMaker.csproj') -c Release -r win-x64 --self-contained true -o $publish -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE) { throw 'Failed to publish CardImageModMaker' }

    $destination = Join-Path $bundle 'templates'
    New-Item -ItemType Directory -Path $destination, $OutputDirectory -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $publish 'CardImageModMaker.exe') -Destination $bundle
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination $bundle
    foreach ($name in 'CardsReader', 'CardImageDirectReplacer', 'CardImageReplacer') {
        foreach ($extension in 'dll', 'json') {
            Copy-Item -LiteralPath (Join-Path $templates "$name.$extension") -Destination $destination
        }
    }
    Compress-Archive -LiteralPath $bundle -DestinationPath $zip -CompressionLevel Optimal -Force
    Copy-Item -LiteralPath $bundle -Destination $OutputDirectory -Recurse -Force
    Get-FileHash -LiteralPath $zip -Algorithm SHA256
}
finally {
    $binRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'bin'))
    if ((Test-Path -LiteralPath $stage) -and (Split-Path -Parent (Resolve-Path -LiteralPath $stage).Path) -eq $binRoot) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
