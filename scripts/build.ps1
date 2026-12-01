<#
.SYNOPSIS
    Restaura ferramentas/pacotes e compila a solução Garimpo.
.EXAMPLE
    ./scripts/build.ps1
    ./scripts/build.ps1 -Configuration Debug
#>
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    Write-Host "==> dotnet tool restore (MGCB fixado em .config/dotnet-tools.json)" -ForegroundColor Cyan
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore falhou ($LASTEXITCODE)" }

    Write-Host "==> dotnet restore" -ForegroundColor Cyan
    dotnet restore Garimpo.sln
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore falhou ($LASTEXITCODE)" }

    Write-Host "==> dotnet build -c $Configuration" -ForegroundColor Cyan
    dotnet build Garimpo.sln -c $Configuration --no-restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet build falhou ($LASTEXITCODE)" }

    $exe = Join-Path $root "src/Garimpo/bin/$Configuration/net10.0-windows/win-x64/Garimpo.exe"
    Write-Host "OK: $exe" -ForegroundColor Green
}
finally {
    Pop-Location
}
