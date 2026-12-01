<#
.SYNOPSIS
    Publica o Garimpo para Windows x64 (autocontido: não exige .NET instalado).
.PARAMETER Output
    Pasta de saída (padrão: publish/win-x64).
.PARAMETER Zip
    Gera também <Output>.zip (pacote para a release) e mostra o SHA-256.
.PARAMETER Verify
    Copia a pasta publicada para um diretório temporário, fora do código-fonte, e executa
    o roteiro automático a partir de lá.
.EXAMPLE
    ./scripts/publish.ps1
    ./scripts/publish.ps1 -Verify
#>
param(
    [string]$Output,
    [switch]$Zip,
    [switch]$Verify
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Output) { $Output = Join-Path $root 'publish/win-x64' }
Push-Location $root
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore falhou ($LASTEXITCODE)" }

    Write-Host "==> dotnet publish (Release, win-x64, self-contained) -> $Output" -ForegroundColor Cyan
    dotnet publish src/Garimpo/Garimpo.csproj -c Release -r win-x64 --self-contained true -o $Output
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($LASTEXITCODE)" }

    $required = @(
        'Garimpo.exe',
        'Content/Textures/sprites.xnb',
        'Content/Textures/font.xnb',
        'Content/Sounds/music_main.xnb',
        'Content/Data/sprites.atlas',
        'Content/Maps/maps.txt'
    )
    foreach ($f in $required) {
        if (-not (Test-Path (Join-Path $Output $f))) { throw "Arquivo ausente na publicação: $f" }
    }

    $maps = (Get-ChildItem (Join-Path $Output 'Content/Maps') -Filter 'level*.txt').Count
    $size = [math]::Round(((Get-ChildItem $Output -Recurse | Measure-Object Length -Sum).Sum / 1MB), 1)
    Write-Host "OK: publicação completa ($maps mapas, $size MB) em $Output" -ForegroundColor Green

    if ($Zip) {
        $zipPath = "$Output.zip"
        if (Test-Path $zipPath) { Remove-Item $zipPath }
        Compress-Archive -Path $Output -DestinationPath $zipPath -CompressionLevel Optimal
        $hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash
        $zipMb = [math]::Round((Get-Item $zipPath).Length / 1MB, 1)
        Write-Host "OK: pacote $zipPath ($zipMb MB) SHA-256 $hash" -ForegroundColor Green
    }

    if ($Verify) {
        $tmp = Join-Path ([IO.Path]::GetTempPath()) ("garimpo-verify-" + [Guid]::NewGuid().ToString('N'))
        Write-Host "==> copiando para $tmp (fora do código-fonte)" -ForegroundColor Cyan
        Copy-Item -Recurse $Output $tmp
        & (Join-Path $PSScriptRoot 'autotest.ps1') -Exe (Join-Path $tmp 'Garimpo.exe') -Out (Join-Path $tmp 'autotest')
        $code = $LASTEXITCODE
        if ($code -ne 0) { throw "verificação da publicação falhou ($code); veja $tmp\autotest" }
        Write-Host "OK: o executável publicado roda fora do repositório ($tmp)" -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
