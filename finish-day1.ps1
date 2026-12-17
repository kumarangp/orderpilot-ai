<#
  OrderPilot AI - Day 1 - finish setup.
  RUN IT AS A FILE (do not paste it into the window):
      cd D:\Projects\OrderPilot
      powershell -ExecutionPolicy Bypass -File .\finish-day1.ps1
#>
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$api = "src/OrderPilot.Api/OrderPilot.Api.csproj"
$server = "NDVBLL2025-23\SQLEXPRESS"

function Read-Secret([string]$prompt) {
    $secure = Read-Host $prompt -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

Write-Host "`n== 1. Clean up the first commit (remove bin/obj and stray file from Git) ==" -ForegroundColor Cyan
if (Test-Path package-lock.json) { Remove-Item package-lock.json }
git rm -r --cached --quiet . | Out-Null      # untrack everything; .gitignore now filters bin/obj on re-add

Write-Host "`n== 2. Patch the vulnerable transitive package (NU1903 warning) ==" -ForegroundColor Cyan
dotnet add $api package Microsoft.Bcl.Cryptography

Write-Host "`n== 3. Save secrets (typed input is hidden) ==" -ForegroundColor Cyan
$gemini  = Read-Secret "Paste your Gemini API key"
$readPwd = Read-Secret "Password you set for orderpilot_reader"
$appPwd  = Read-Secret "Password you set for orderpilot_app"

dotnet user-secrets set "Ai:ApiKey" $gemini --project $api | Out-Null
dotnet user-secrets set "ConnectionStrings:WwiReadOnly" "Server=$server;Database=WideWorldImporters;User Id=orderpilot_reader;Password=$readPwd;TrustServerCertificate=True;Application Name=OrderPilot.AiTools" --project $api | Out-Null
dotnet user-secrets set "ConnectionStrings:OrderPilot" "Server=$server;Database=OrderPilot;User Id=orderpilot_app;Password=$appPwd;TrustServerCertificate=True;Application Name=OrderPilot.Api" --project $api | Out-Null
Remove-Variable gemini, readPwd, appPwd
Write-Host "Saved. Keys stored:" -ForegroundColor Green
dotnet user-secrets list --project $api | ForEach-Object { ($_ -split '=')[0] }

Write-Host "`n== 4. Build .NET ==" -ForegroundColor Cyan
dotnet build OrderPilot.slnx
if ($LASTEXITCODE -ne 0) { throw "Build failed - copy the errors above to Claude." }

Write-Host "`n== 5. Install and build React ==" -ForegroundColor Cyan
Push-Location web
npm install --no-audit --no-fund
npm run build
if ($LASTEXITCODE -ne 0) { Pop-Location; throw "React build failed - copy the errors above to Claude." }
Pop-Location

Write-Host "`n== 6. Commit the clean Day 1 ==" -ForegroundColor Cyan
git add .
git commit -m "Day 1: starter code, React setup page, DB scripts; remove build output from Git" | Select-Object -Last 3

Write-Host "`nAll done. Now start the app (two terminals):" -ForegroundColor Green
Write-Host "  1) dotnet run --project src/OrderPilot.Api --launch-profile http"
Write-Host "  2) cd web; npm run dev     -> open http://localhost:5173"
