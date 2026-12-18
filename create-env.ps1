<#  Creates the .env file Docker Compose needs (input is hidden). Double-click create-env.cmd.  #>
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (Test-Path .env) {
    $answer = Read-Host ".env already exists. Overwrite it? (y/n)"
    if ($answer -ne "y") { Write-Host "Kept the existing .env."; exit 0 }
}

function Read-Secret([string]$prompt) {
    $secure = Read-Host $prompt -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

function Read-SqlPassword([string]$name) {
    while ($true) {
        $p = Read-Secret "Password for $name"
        $ok = $p.Length -ge 8 -and $p -cmatch '[A-Z]' -and $p -cmatch '[a-z]' -and $p -match '\d' -and $p -match '[^A-Za-z0-9]'
        if ($p -match "[`"'\$\s]") { Write-Host "  Please avoid quotes, `$ and spaces." -ForegroundColor Yellow; continue }
        if (-not $ok) { Write-Host "  Needs 8+ chars with upper, lower, digit and symbol (e.g. ! # @)." -ForegroundColor Yellow; continue }
        return $p
    }
}

Write-Host "These are for the SQL Server INSIDE Docker. They can differ from your local SQL Express ones.`n" -ForegroundColor Cyan
$sa     = Read-SqlPassword "sa (Docker SQL admin)"
$reader = Read-SqlPassword "orderpilot_reader"
$app    = Read-SqlPassword "orderpilot_app"
$gemini = Read-Secret "Gemini API key"

@"
SA_PASSWORD=$sa
READER_PASSWORD=$reader
APP_PASSWORD=$app
GEMINI_API_KEY=$gemini
GEMINI_MODEL=gemini-3.5-flash-lite
API_ENVIRONMENT=Development
"@ | Set-Content -Path .env -Encoding Ascii

Remove-Variable sa, reader, app, gemini
Write-Host "`n.env created (it is in .gitignore, so it will never be committed)." -ForegroundColor Green
Write-Host "Next: docker compose up -d --build"
