# Build script for DeviceSwitcher projects
# Builds MouseSwitcher.App and ControllerSwitcher.App as single-file executables in Release mode

param(
    [switch]$SelfContained = $false,
    [string]$Runtime = ""
)

$ErrorActionPreference = "Stop"

Write-Host "Building DeviceSwitcher projects..." -ForegroundColor Cyan

# Get the solution directory (parent of tools folder)
$SolutionDir = Split-Path -Parent $PSScriptRoot
$BinDir = Join-Path $SolutionDir "bin"

# Create bin directory if it doesn't exist
if (-not (Test-Path $BinDir)) {
    New-Item -ItemType Directory -Path $BinDir -Force | Out-Null
    Write-Host "Created bin directory: $BinDir" -ForegroundColor Green
}

# Build parameters
$PublishParams = @{
    PublishSingleFile = "true"
    PublishTrimmed = "false"
}

# Add self-contained and runtime parameters if specified
if ($SelfContained) {
    $PublishParams["SelfContained"] = "true"
    Write-Host "Building as self-contained executables" -ForegroundColor Yellow
} else {
    $PublishParams["SelfContained"] = "false"
    Write-Host "Building as framework-dependent executables" -ForegroundColor Yellow
}

if ($Runtime) {
    $PublishParams["Runtime"] = $Runtime
    Write-Host "Targeting runtime: $Runtime" -ForegroundColor Yellow
}

# Build MouseSwitcher.App
Write-Host "`nBuilding MouseSwitcher.App..." -ForegroundColor Cyan
$MouseSwitcherProject = Join-Path $SolutionDir "MouseSwitcher.App\MouseSwitcher.App.csproj"
$MouseSwitcherOutput = Join-Path $BinDir "MouseSwitcher.App"

$MouseParamsString = ($PublishParams.GetEnumerator() | ForEach-Object { "-p:$($_.Key)=`"$($_.Value)`"" }) -join " "

try {
    $MouseCommand = "dotnet publish `"$MouseSwitcherProject`" -c Release -o `"$MouseSwitcherOutput`" $MouseParamsString"
    Write-Host "Running: $MouseCommand" -ForegroundColor Gray
    Invoke-Expression $MouseCommand
    
    if ($LASTEXITCODE -eq 0) {
        Write-Host "MouseSwitcher.App built successfully!" -ForegroundColor Green
        Write-Host "Output: $MouseSwitcherOutput" -ForegroundColor Gray
    } else {
        Write-Host "Failed to build MouseSwitcher.App" -ForegroundColor Red
        exit $LASTEXITCODE
    }
} catch {
    Write-Host "Error building MouseSwitcher.App: $_" -ForegroundColor Red
    exit 1
}

# Build ControllerSwitcher.App
Write-Host "`nBuilding ControllerSwitcher.App..." -ForegroundColor Cyan
$ControllerSwitcherProject = Join-Path $SolutionDir "ControllerSwitcher.App\ControllerSwitcher.App.csproj"
$ControllerSwitcherOutput = Join-Path $BinDir "ControllerSwitcher.App"

$ControllerParamsString = ($PublishParams.GetEnumerator() | ForEach-Object { "-p:$($_.Key)=`"$($_.Value)`"" }) -join " "

try {
    $ControllerCommand = "dotnet publish `"$ControllerSwitcherProject`" -c Release -o `"$ControllerSwitcherOutput`" $ControllerParamsString"
    Write-Host "Running: $ControllerCommand" -ForegroundColor Gray
    Invoke-Expression $ControllerCommand
    
    if ($LASTEXITCODE -eq 0) {
        Write-Host "ControllerSwitcher.App built successfully!" -ForegroundColor Green
        Write-Host "Output: $ControllerSwitcherOutput" -ForegroundColor Gray
    } else {
        Write-Host "Failed to build ControllerSwitcher.App" -ForegroundColor Red
        exit $LASTEXITCODE
    }
} catch {
    Write-Host "Error building ControllerSwitcher.App: $_" -ForegroundColor Red
    exit 1
}

Write-Host "`nBuild completed successfully!" -ForegroundColor Green
Write-Host "Executables are in: $BinDir" -ForegroundColor Cyan

# List the built executables
Write-Host "`nBuilt executables:" -ForegroundColor Cyan
Get-ChildItem -Path $BinDir -Recurse -Filter "*.exe" | ForEach-Object {
    $size = [math]::Round($_.Length / 1MB, 2)
    Write-Host "  $($_.FullName) ($size MB)" -ForegroundColor Gray
}
