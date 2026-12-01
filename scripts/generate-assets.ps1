<#
.SYNOPSIS
    Regenera sprites, fonte, sons, ícone e o Content.mgcb a partir de tools/Garimpo.AssetGen.
.DESCRIPTION
    Os arquivos gerados já estão no repositório; rode apenas depois de alterar a arte ou os sons.
    Uma pré-visualização ampliada é gravada em artifacts/preview.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
dotnet run --project (Join-Path $root 'tools/Garimpo.AssetGen') -c Release -- $root
if ($LASTEXITCODE -ne 0) { throw "geração de recursos falhou ($LASTEXITCODE)" }
