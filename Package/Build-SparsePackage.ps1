<#
.SYNOPSIS
    Windows 11 Birincil Sağ Tık Menüsü için Sparse Package (.msix) oluşturma ve kaydetme yardımcı betiği.
    Not: Windows SDK (makeappx.exe ve signtool.exe) kurulu ortamlarda çalıştırılır.
#>
param(
    [string]$Configuration = "Release",
    [string]$CertSubject = "CN=ScreenClipboardAssistantDev"
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$BinDir = Join-Path $ProjectRoot "bin\$Configuration\net11.0-windows"
$OutMsix = Join-Path $ProjectRoot "ScreenClipboardAssistant.msix"

$MakeAppx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "makeappx.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
$SignTool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName

if (-not $MakeAppx -or -not $SignTool) {
    Write-Warning "Windows SDK araçları (makeappx.exe / signtool.exe) bulunamadı."
    Write-Host "Klasik HKCU sağ tık menüsü uygulama içinden yönetici izni gerekmeden anında kullanılabilir."
    exit 1
}

Write-Host "Sparse Package oluşturuluyor: $OutMsix"
& $MakeAppx pack /d $PSScriptRoot /p $OutMsix /nv /o

Write-Host "Geliştirici sertifikası oluşturuluyor ve paket imzalanıyor..."
$cert = New-SelfSignedCertificate -Type Custom -Subject $CertSubject -KeyUsage DigitalSignature -FriendlyName "ScreenClipboardAssistant Dev" -CertStoreLocation "Cert:\CurrentUser\My" -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
& $SignTool sign /fd SHA256 /sha1 $cert.Thumbprint $OutMsix

Write-Host "Sparse Package harici konum ile kaydediliyor: $BinDir"
Add-AppxPackage -Path $OutMsix -ExternalLocation $BinDir
Write-Host "Tamamlandı! Windows 11 birincil sağ tık menüsü etkinleştirildi."
