<#
.SYNOPSIS
    Executa o roteiro automático do jogo (capturas de tela, desempenho, pausa, foco, escala, ranking).
.DESCRIPTION
    Abre o Garimpo.exe com --autotest; ele navega sozinho pelas telas, joga com piloto automático,
    grava PNGs e autotest.log na pasta de saída e encerra. Preferências/ranking do teste ficam numa
    subpasta própria (não toca no ranking real do usuário).
.PARAMETER Exe
    Caminho do Garimpo.exe (padrão: build Release).
.PARAMETER Out
    Pasta de saída (padrão: artifacts/autotest/<data-hora>).
.PARAMETER NoAudio
    Simula ausência de dispositivo de áudio.
.PARAMETER Fullscreen
    Inclui alternância de tela cheia no roteiro.
#>
param(
    [string]$Exe,
    [string]$Out,
    [switch]$NoAudio,
    [switch]$Fullscreen
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Exe) { $Exe = Join-Path $root 'src/Garimpo/bin/Release/net10.0-windows/win-x64/Garimpo.exe' }
if (-not (Test-Path $Exe)) { throw "Executável não encontrado: $Exe (rode scripts/build.ps1)" }
if (-not $Out) { $Out = Join-Path $root ("artifacts/autotest/" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
New-Item -ItemType Directory -Force -Path $Out | Out-Null

$argsList = @('--autotest', "`"$Out`"")
if ($NoAudio) { $argsList += '--no-audio' }
if ($Fullscreen) { $argsList += '--autotest-fullscreen' }

Write-Host "==> $Exe $($argsList -join ' ')" -ForegroundColor Cyan
$p = Start-Process -FilePath $Exe -ArgumentList $argsList -PassThru
if (-not $p.WaitForExit(300000)) {
    $p.Kill()
    throw 'roteiro automático excedeu 5 minutos'
}

$log = Join-Path $Out 'autotest.log'
if (Test-Path $log) { Get-Content $log | Where-Object { $_ -notmatch 'captura:' } }
$err = Join-Path $Out 'erro.log'
if (Test-Path $err) { Write-Host '--- erro.log ---' -ForegroundColor Red; Get-Content $err }

Write-Host "Capturas e log: $Out"
if ($p.ExitCode -ne 0) {
    Write-Host "FALHOU (código $($p.ExitCode))" -ForegroundColor Red
}
else {
    Write-Host 'OK: roteiro automático aprovado' -ForegroundColor Green
}

exit $p.ExitCode
