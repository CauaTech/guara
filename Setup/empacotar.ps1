# Monta o pacote de distribuição do Guará em D:\Trabalhos\Setups.
# Pré-requisito: dotnet publish já executado (Release, win-x64, single-file).
$ErrorActionPreference = 'Stop'

$raiz    = Split-Path $PSScriptRoot -Parent   # D:\Trabalhos\Guara
$pacote  = 'D:\Trabalhos\Setups\Guara-Antivirus'
$gui     = Join-Path $raiz 'Guara.Gui\bin\Release\net10.0-windows\win-x64\publish\Guara.Gui.exe'
$cli     = Join-Path $raiz 'Guara.Cli\bin\Release\net10.0\win-x64\publish\Guara.Cli.exe'

if (Test-Path $pacote) { Remove-Item $pacote -Recurse -Force -Confirm:$false }
New-Item -ItemType Directory -Force $pacote | Out-Null

Copy-Item $gui (Join-Path $pacote 'GuaraAntivirus.exe')
Copy-Item $cli (Join-Path $pacote 'guara.exe')
Copy-Item (Join-Path $PSScriptRoot 'instalar.bat'),(Join-Path $PSScriptRoot 'instalar.ps1'),
          (Join-Path $PSScriptRoot 'desinstalar.bat'),(Join-Path $PSScriptRoot 'desinstalar.ps1'),
          (Join-Path $PSScriptRoot 'LEIA-ME.txt') $pacote

Compress-Archive -Path "$pacote\*" -DestinationPath "$pacote.zip" -Force
Write-Host "Pacote pronto: $pacote (e $pacote.zip)"
