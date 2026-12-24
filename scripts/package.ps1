<#
.SYNOPSIS
    Builds YesMusic and packages it into a Tizen TPK package for Samsung TVs.
#>
param(
    [string]$Configuration = "Release"
)

Write-Host "Building YesMusic core (C++)..." -ForegroundColor Cyan
if (!(Test-Path "core/build")) {
    New-Item -ItemType Directory -Force -Path "core/build" | Out-Null
}
Push-Location "core/build"
cmake .. -DCMAKE_BUILD_TYPE=$Configuration
cmake --build . --config $Configuration
Pop-Location

Write-Host "Building YesMusic C# App (.NET Tizen)..." -ForegroundColor Cyan
dotnet build "app/YesMusic/YesMusic.csproj" -c $Configuration

Write-Host "Build complete! Output binaries are in app/YesMusic/bin/$Configuration" -ForegroundColor Green
Write-Host "To package into a .tpk file for Tizen TV, run Tizen Studio CLI package command or install via IDE." -ForegroundColor Yellow
