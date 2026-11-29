# Instalador do Guará Antivírus (uso interno).
# Copia o programa para %LOCALAPPDATA%\Guará\App, cria atalhos, registra o
# início com o Windows (escondido na bandeja) e deixa o comando "guara"
# disponível no terminal.
$ErrorActionPreference = 'Stop'

$origem  = $PSScriptRoot
$destino = Join-Path $env:LOCALAPPDATA 'Guará\App'

# Fecha uma instância aberta (instalação por cima = atualização)
Get-Process GuaraAntivirus -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600

New-Item -ItemType Directory -Force $destino | Out-Null
Copy-Item (Join-Path $origem 'GuaraAntivirus.exe') $destino -Force
Copy-Item (Join-Path $origem 'guara.exe') $destino -Force
Copy-Item (Join-Path $origem 'LEIA-ME.txt') $destino -Force

$exe = Join-Path $destino 'GuaraAntivirus.exe'

# Atalhos: área de trabalho e menu Iniciar
$shell = New-Object -ComObject WScript.Shell
$pastas = @(
    [Environment]::GetFolderPath('Desktop'),
    (Join-Path ([Environment]::GetFolderPath('StartMenu')) 'Programs')
)
foreach ($pasta in $pastas) {
    $atalho = $shell.CreateShortcut((Join-Path $pasta 'Guará Antivírus.lnk'))
    $atalho.TargetPath = $exe
    $atalho.WorkingDirectory = $destino
    $atalho.Description = 'Guará Antivírus — gratuito e de código aberto'
    $atalho.Save()
}

# Inicia com o Windows, escondido na bandeja (perto do relógio)
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' `
    -Name 'GuaraAntivirus' -Value "`"$exe`" --bandeja"

# Comando "guara" no terminal (CLI)
$caminhoUsuario = [Environment]::GetEnvironmentVariable('Path', 'User')
if ($caminhoUsuario -notlike "*$destino*") {
    [Environment]::SetEnvironmentVariable('Path', ($caminhoUsuario.TrimEnd(';') + ';' + $destino), 'User')
}

Start-Process $exe
Write-Host ''
Write-Host '  Pronto! O Guará está instalado e aberto.'
Write-Host '  Ele inicia junto com o Windows, quietinho na bandeja.'
Write-Host ''
Write-Host '  Primeiro passo: na aba "Base de ameaças", importe a lista de hashes'
Write-Host '  que você recebeu junto com este instalador (se houver).'
