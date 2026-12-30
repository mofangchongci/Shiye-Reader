param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$project = 'src/ReaderWin.csproj'
dotnet restore $project -r win-x64 -p:SelfContained=true --locked-mode
if ($LASTEXITCODE) { throw 'Restore failed' }
dotnet publish $project -c Release -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o out/build
if ($LASTEXITCODE) { throw 'Publish failed' }
if (!$SkipTests) {
    New-Item -ItemType Directory -Force out/check | Out-Null
    Copy-Item -LiteralPath out/build/ReaderWin.exe -Destination out/check/ReaderWin.exe -Force
    $test = Start-Process -FilePath .\out\check\ReaderWin.exe -ArgumentList '--test' -WindowStyle Hidden -PassThru -Wait
    Get-Content -LiteralPath out/check/test.log
    if ($test.ExitCode -ne 0) { throw 'Tests failed' }
}
New-Item -ItemType Directory -Force dist | Out-Null
$zip = 'dist/Shiye-Reader-v0.1.1-beta-win-x64.zip'
Compress-Archive -LiteralPath 'out/build/ReaderWin.exe','LICENSE','THIRD_PARTY.md','licenses','docs/阅读操作.md','PRIVACY.md' -DestinationPath $zip -Force
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
"$hash  Shiye-Reader-v0.1.1-beta-win-x64.zip" | Set-Content -Encoding ascii -LiteralPath dist/SHA256SUMS.txt
