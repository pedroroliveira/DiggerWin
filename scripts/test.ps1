<#
.SYNOPSIS
    Executa os testes de lógica (xUnit) e, opcionalmente, o roteiro automático do jogo.
.PARAMETER AutoTest
    Também abre o jogo compilado e executa o roteiro automático (janela visível por ~40 s).
.EXAMPLE
    ./scripts/test.ps1
    ./scripts/test.ps1 -AutoTest
#>
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [switch]$AutoTest
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    Write-Host "==> dotnet test -c $Configuration" -ForegroundColor Cyan
    dotnet test tests/Garimpo.Core.Tests/Garimpo.Core.Tests.csproj -c $Configuration --logger "console;verbosity=normal"
    if ($LASTEXITCODE -ne 0) { throw "testes falharam ($LASTEXITCODE)" }

    if ($AutoTest) {
        dotnet build src/Garimpo/Garimpo.csproj -c $Configuration
        if ($LASTEXITCODE -ne 0) { throw "build do jogo falhou ($LASTEXITCODE)" }
        $exe = Join-Path $root "src/Garimpo/bin/$Configuration/net10.0-windows/win-x64/Garimpo.exe"
        & (Join-Path $PSScriptRoot 'autotest.ps1') -Exe $exe
        if ($LASTEXITCODE -ne 0) { throw "roteiro automático falhou ($LASTEXITCODE)" }
    }

    Write-Host "OK: testes aprovados" -ForegroundColor Green
}
finally {
    Pop-Location
}
