$ErrorActionPreference = "Stop"

$sourceDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$gameDir = if ($env:STS2_DIR) {
    $env:STS2_DIR
} else {
    throw "STS2_DIR environment variable is not set. Please set it to the game root directory (e.g., D:\yaorz\tools\steam\steamapps\common\Slay the Spire 2)."
}
$scratchDir = Resolve-Path (Join-Path $sourceDir "..\_mod_sources\_scratch")
$publishDir = Join-Path $sourceDir "bin\Release\win-x64\publish"
$blankDir = Join-Path $sourceDir "blank_release\CardImageModMaker"
$blankZip = Join-Path $sourceDir "blank_release\CardImageModMaker.zip"
$templateDir = Join-Path $blankDir "templates"

New-Item -ItemType Directory -Force -Path $scratchDir | Out-Null

$env:DOTNET_CLI_HOME = $gameDir
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:TEMP = $scratchDir
$env:TMP = $scratchDir

dotnet publish (Join-Path $sourceDir "CardImageModMaker.csproj") -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:DebugType=None /p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

if (Test-Path $blankDir) {
    Remove-Item -LiteralPath $blankDir -Recurse -Force
}
if (Test-Path $blankZip) {
    Remove-Item -LiteralPath $blankZip -Force
}

New-Item -ItemType Directory -Force -Path $blankDir | Out-Null
Copy-Item -Force (Join-Path $publishDir "*") $blankDir -Recurse
# Remove empty locale directories created by the .NET publish process
Get-ChildItem $blankDir -Directory | Where-Object { (Get-ChildItem $_.FullName -Recurse -Force | Measure-Object).Count -eq 0 } | Remove-Item -Recurse -Force
New-Item -ItemType Directory -Force -Path $templateDir | Out-Null
Copy-Item -Force (Join-Path $sourceDir "README.md") (Join-Path $blankDir "README.md")
$sourceTemplateDir = Join-Path $sourceDir "templates"
$cardImageTemplateDll = Join-Path $sourceTemplateDir "CardImageReplacer.dll"
$cardImageTemplateJson = Join-Path $sourceTemplateDir "CardImageReplacer.json"
$cardsReaderCandidateDll = Join-Path $gameDir "Mods\CardsReader\CardsReader.dll"
$cardsReaderCandidateJson = Join-Path $gameDir "Mods\CardsReader\CardsReader.json"
$cardsReaderTemplateDll = if (Test-Path $cardsReaderCandidateDll) { $cardsReaderCandidateDll } else { Join-Path $sourceTemplateDir "CardsReader.dll" }
$cardsReaderTemplateJson = if (Test-Path $cardsReaderCandidateJson) { $cardsReaderCandidateJson } else { Join-Path $sourceTemplateDir "CardsReader.json" }

Copy-Item -Force $cardImageTemplateDll (Join-Path $templateDir "CardImageReplacer.dll")
Copy-Item -Force $cardImageTemplateJson (Join-Path $templateDir "CardImageReplacer.json")
Copy-Item -Force (Join-Path $sourceTemplateDir "CardImageDirectReplacer.dll") (Join-Path $templateDir "CardImageDirectReplacer.dll")
Copy-Item -Force (Join-Path $sourceTemplateDir "CardImageDirectReplacer.json") (Join-Path $templateDir "CardImageDirectReplacer.json")
Copy-Item -Force $cardsReaderTemplateDll (Join-Path $templateDir "CardsReader.dll")
Copy-Item -Force $cardsReaderTemplateJson (Join-Path $templateDir "CardsReader.json")

Compress-Archive -Path $blankDir -DestinationPath $blankZip -CompressionLevel Optimal

Write-Host "Published blank release to $blankDir"
Write-Host "Published blank release zip to $blankZip"
