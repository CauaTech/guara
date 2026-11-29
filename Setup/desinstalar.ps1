# Desinstalador do Guará Antivírus. Remove programa, atalhos, início com o
# Windows e o comando "guara". A base de ameaças e a toca (quarentena) ficam
# no disco, caso você reinstale depois.
$ErrorActionPreference = 'SilentlyContinue'

$destino = Join-Path $env:LOCALAPPDATA 'Guará\App'

Get-Process GuaraAntivirus | Stop-Process -Force
Start-Sleep -Milliseconds 600

Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'GuaraAntivirus'

$pastas = @(
    [Environment]::GetFolderPath('Desktop'),
    (Join-Path ([Environment]::GetFolderPath('StartMenu')) 'Programs')
)
foreach ($pasta in $pastas) { Remove-Item (Join-Path $pasta 'Guará Antivírus.lnk') -Force }

$caminhoUsuario = [Environment]::GetEnvironmentVariable('Path', 'User')
if ($caminhoUsuario) {
    $novo = ($caminhoUsuario -split ';' | Where-Object { $_ -and $_ -ne $destino }) -join ';'
    [Environment]::SetEnvironmentVariable('Path', $novo, 'User')
}

Remove-Item $destino -Recurse -Force -Confirm:$false

Write-Host ''
Write-Host '  O Guará foi desinstalado.'
Write-Host "  Sua base de ameaças e a toca continuam em $env:LOCALAPPDATA\Guará,"
Write-Host '  caso um dia você reinstale. Pode apagar essa pasta se não quiser mais.'
