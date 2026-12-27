param([switch]$WithService)
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
  if ($WithService) {
    Write-Host ">> Iniciando Service (consola)..." -ForegroundColor Cyan
    $svc = Start-Process pwsh -ArgumentList "-NoExit","-Command","dotnet run --project src/GimboWall.Service" -PassThru
    Start-Sleep 1
    Write-Host ">> Iniciando UI..." -ForegroundColor Cyan
    dotnet run --project src/GimboWall.UI
  } else {
    Write-Host ">> Dev UI (1 terminal, engine embebido)..." -ForegroundColor Green
    dotnet run --project src/GimboWall.UI
  }
} finally {
  # With its children: dotnet run and the service itself.
  if ($svc -and !$svc.HasExited) { $svc.Kill($true) }
  Pop-Location
}
