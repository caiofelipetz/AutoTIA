param(
    [int[]]$Versions = @(17, 18, 19, 20, 21),
    [string]$Configuration = "Release",
    [string]$SchemasDir = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$srcDir = Join-Path $repoRoot "src\TiaMcpServer"
$runtimeRoot = Join-Path $repoRoot "runtime"

$projectMap = @{
    17 = @{ Csproj = "TiaMcpServer.V17.csproj"; Bin = "bin-v17" }
    18 = @{ Csproj = "TiaMcpServer.V18.csproj"; Bin = "bin-v18" }
    19 = @{ Csproj = "TiaMcpServer.V19.csproj"; Bin = "bin-v19" }
    20 = @{ Csproj = "TiaMcpServer.V20.csproj"; Bin = "bin-v20" }
    21 = @{ Csproj = "TiaMcpServer.csproj";     Bin = "bin" }
}

foreach ($ver in $Versions) {
    if (-not $projectMap.ContainsKey($ver)) {
        throw "Unsupported TIA version: $ver"
    }
    $entry = $projectMap[$ver]
    $csprojPath = Join-Path $srcDir $entry.Csproj
    Write-Host "=== Building TIA V$ver ($($entry.Csproj)) ===" -ForegroundColor Cyan

    $buildArgs = @($csprojPath, "-c", $Configuration)
    if (-not [string]::IsNullOrWhiteSpace($SchemasDir)) {
        $buildArgs += "-p:SimaticMlSchemasDir=$SchemasDir"
    }
    dotnet build @buildArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed for TIA V$ver"
    }

    $outDir = Join-Path $srcDir "$($entry.Bin)\$Configuration\net48"
    $destDir = Join-Path $runtimeRoot "v$ver"
    New-Item -ItemType Directory -Force -Path $destDir | Out-Null
    Copy-Item -Path (Join-Path $outDir "*") -Destination $destDir -Recurse -Force
    Write-Host "Copied V$ver runtime to $destDir" -ForegroundColor Green
}

$offlineProj = Join-Path $repoRoot "src\OfflineReader\TiaMcp.OfflineReader.csproj"
if (Test-Path $offlineProj) {
    Write-Host "=== Building OfflineReader (net10.0 win-x64) ===" -ForegroundColor Cyan
    dotnet publish $offlineProj -c $Configuration -r win-x64 --self-contained true
    $offlineOut = Join-Path $repoRoot "src\OfflineReader\bin\$Configuration\net10.0\win-x64\publish\TiaMcp.OfflineReader.exe"
    if (Test-Path $offlineOut) {
        foreach ($ver in $Versions) {
            Copy-Item -Path $offlineOut -Destination (Join-Path $runtimeRoot "v$ver") -Force
        }
        Write-Host "Copied TiaMcp.OfflineReader.exe to runtime folders" -ForegroundColor Green
    }
}

Write-Host "Done! Use tia.cmd --doctor to verify your TIA Portal environment." -ForegroundColor Green
