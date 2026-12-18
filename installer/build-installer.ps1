$ErrorActionPreference = "Stop"

$outDir = "Installer/TeamTrack"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

Write-Host "Publishing single-file self-contained Windows x64 TeamTrack.exe..."
dotnet publish src/Agent/TeamTrack.Agent.App/TeamTrack.Agent.App.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false `
  -o $outDir

# Ensure strictly one single file in Installer/TeamTrack/
Get-ChildItem -Path $outDir -Filter "*.pdb" | Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "Single-file executable ready at $outDir/TeamTrack.exe"

$iscc = Get-Command iscc -ErrorAction SilentlyContinue
if ($iscc) {
    Write-Host "Building Inno Setup installer..."
    & iscc.exe installer/TeamTrackAgent.iss
    Write-Host "Installer created in Installer/"
}
