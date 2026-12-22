param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$svcName = "GimboWall"

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
  Write-Host "Administrator rights required: run this script from an elevated PowerShell (Run as administrator)."
  exit 1
}

$existing = Get-Service -Name $svcName -ErrorAction SilentlyContinue

if ($Uninstall) {
  if (-not $existing) { Write-Host "The $svcName service is not installed."; exit 0 }
  if ($existing.Status -ne 'Stopped') { Stop-Service -Name $svcName -Force }
  sc.exe delete $svcName | Out-Null
  if ($LASTEXITCODE -ne 0) { Write-Host "Could not remove the $svcName service (sc.exe exit code $LASTEXITCODE)."; exit 1 }
  Write-Host "Removed"
  exit 0
}

# Runs as SYSTEM: from a user-writable folder any user process could swap its files. Only Program Files is admin-only.
$programFiles = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
$root = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\') + '\'
if (-not $root.StartsWith($programFiles.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
  Write-Host "The service can only be registered from the Program Files folder. Install Gimbo Wall with the setup first, then run install.ps1 from its installation folder."
  exit 1
}

$svcPath = Join-Path $root "GimboWall.Service.exe"
if (-not (Test-Path $svcPath)) { Write-Host "Not found: $svcPath"; exit 1 }

if ($existing) {
  $current = (Get-CimInstance Win32_Service -Filter "Name='$svcName'").PathName.Trim('"')
  if ($current -ne $svcPath) {
    Write-Host "The $svcName service already exists for $current. Remove it first with: install.ps1 -Uninstall"
    exit 1
  }
} else {
  New-Service -Name $svcName -BinaryPathName "`"$svcPath`"" -StartupType Automatic -DisplayName "Gimbo Wall Firewall" `
    -Description "Gimbo Wall per-application firewall (default-deny). The service takes over while the desktop application is closed." | Out-Null
}
# Started before the Windows Firewall service, the default-deny fails at boot; also set for a service registered by an older version.
sc.exe config $svcName depend= MpsSvc | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "Warning: could not make the $svcName service depend on the Windows Firewall service (sc.exe exit code $LASTEXITCODE)." }
# After a crash the recovery task opens the network again; without a restart the PC then stays unprotected until the next boot.
sc.exe failure $svcName reset= 86400 actions= restart/10000/restart/60000// | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "Warning: could not make Windows restart the $svcName service after a crash (sc.exe exit code $LASTEXITCODE)." }
if ((Get-Service -Name $svcName).Status -ne 'Running') { Start-Service -Name $svcName -ErrorAction Stop }

Write-Host "Installed and started as a SYSTEM service. Launch GimboWall.exe for the interface."
Write-Host "While the desktop application is open it owns the firewall engine; the service resumes protection when it closes."
