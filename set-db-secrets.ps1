<#  Re-save the two SQL connection strings in user-secrets (input is hidden).
    Double-click set-db-secrets.cmd to run it.  #>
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

$readPwd = Read-Secret "New password for orderpilot_reader (same as in SSMS)"
$appPwd  = Read-Secret "New password for orderpilot_app (same as in SSMS)"

dotnet user-secrets set "ConnectionStrings:WwiReadOnly" "Server=$server;Database=WideWorldImporters;User Id=orderpilot_reader;Password=$readPwd;TrustServerCertificate=True;Application Name=OrderPilot.AiTools" --project $api | Out-Null
dotnet user-secrets set "ConnectionStrings:OrderPilot" "Server=$server;Database=OrderPilot;User Id=orderpilot_app;Password=$appPwd;TrustServerCertificate=True;Application Name=OrderPilot.Api" --project $api | Out-Null
Remove-Variable readPwd, appPwd
Write-Host "`nSaved. Restart the API (Ctrl+C, then dotnet run ...) and click 'Check again'." -ForegroundColor Green
