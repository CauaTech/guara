# Monta o pacote de distribuição do Guará (o .zip que vai para o release).
#
# Faz tudo: compila em Release, publica os dois executáveis autocontidos e
# junta com os scripts de instalação. Saída em Guara/Release/.
$ErrorActionPreference = 'Stop'

$raiz   = Split-Path $PSScriptRoot -Parent        # D:\Trabalhos\Guara
$saida  = Join-Path $raiz 'Release'
$pacote = Join-Path $saida 'Guara-Antivirus'

Write-Host 'Publicando a interface gráfica...'
dotnet publish (Join-Path $raiz 'Guara.Gui') -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -v minimal --nologo | Out-Null

Write-Host 'Publicando a linha de comando...'
dotnet publish (Join-Path $raiz 'Guara.Cli') -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -v minimal --nologo | Out-Null

$gui = Join-Path $raiz 'Guara.Gui\bin\Release\net10.0-windows\win-x64\publish\Guara.Gui.exe'
$cli = Join-Path $raiz 'Guara.Cli\bin\Release\net10.0\win-x64\publish\Guara.Cli.exe'
foreach ($exe in @($gui, $cli)) {
    if (-not (Test-Path $exe)) { throw "Não encontrei o executável publicado: $exe" }
}

if (Test-Path $pacote) { Remove-Item $pacote -Recurse -Force -Confirm:$false }
New-Item -ItemType Directory -Force $pacote | Out-Null

Copy-Item $gui (Join-Path $pacote 'GuaraAntivirus.exe')
Copy-Item $cli (Join-Path $pacote 'guara.exe')
Copy-Item (Join-Path $PSScriptRoot 'instalar.bat'),(Join-Path $PSScriptRoot 'instalar.ps1'),
          (Join-Path $PSScriptRoot 'desinstalar.bat'),(Join-Path $PSScriptRoot 'desinstalar.ps1'),
          (Join-Path $PSScriptRoot 'LEIA-ME.txt') $pacote

$zip = "$pacote.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path "$pacote\*" -DestinationPath $zip

# O SHA-256 vai no release para quem quiser conferir o download.
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
$tamanho = (Get-Item $zip).Length / 1MB

Write-Host ''
Write-Host ('Pacote pronto: {0}' -f $zip)
Write-Host ('Tamanho: {0:N1} MB' -f $tamanho)
Write-Host ('SHA-256: {0}' -f $hash)
$hash | Set-Content "$zip.sha256" -NoNewline -Encoding ascii
