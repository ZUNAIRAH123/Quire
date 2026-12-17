<#
.SYNOPSIS
    Prepares the Quire shop on a Windows PC.
.DESCRIPTION
    Checks the tools, stores the admin account in .NET user secrets (outside the project folder),
    restores the packages and builds the solution. It is safe to run again.
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts\setup.ps1
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts\setup.ps1 -ConnectionString "Server=localhost\SQLEXPRESS;Database=QuireStore;Trusted_Connection=True;TrustServerCertificate=True"
#>
param(
    # Leave empty to use SQL Server LocalDB, which comes with Visual Studio.
    [string]$ConnectionString = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\Quire.Web\Quire.Web.csproj"

function Assert-Success([string]$step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed. Read the message above, fix it and run this script again." }
}

Write-Host "Checking the tools..."
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "The .NET SDK was not found. Install the .NET 10 SDK from https://dotnet.microsoft.com/download"
}
if (-not (& dotnet --list-sdks | Where-Object { $_ -like "10.*" })) {
    throw "The .NET 10 SDK was not found. Install it from https://dotnet.microsoft.com/download"
}
if ($ConnectionString -eq "" -and -not (Get-Command sqllocaldb -ErrorAction SilentlyContinue)) {
    throw "SQL Server LocalDB was not found. Add 'SQL Server Express LocalDB' in the Visual Studio Installer, or pass -ConnectionString."
}

Write-Host ""
Write-Host "Choose the admin account for the shop."
$email = Read-Host "Admin email"
if ($email -notmatch "^[^@\s]+@[^@\s]+$") { throw "That is not an email address." }

$secure = Read-Host "Admin password (10 or more characters, with a letter and a number)" -AsSecureString
$password = (New-Object System.Net.NetworkCredential("", $secure)).Password
if ($password.Length -lt 10 -or $password -cnotmatch "[a-z]" -or $password -notmatch "[0-9]") {
    throw "Use at least 10 characters, with a lower case letter and a number."
}

Write-Host "Saving the settings in user secrets..."
& dotnet user-secrets set "Seed:AdminEmail" $email --project $project | Out-Null
Assert-Success "Saving the admin email"
& dotnet user-secrets set "Seed:AdminPassword" $password --project $project | Out-Null
Assert-Success "Saving the admin password"
if ($ConnectionString -ne "") {
    & dotnet user-secrets set "ConnectionStrings:DefaultConnection" $ConnectionString --project $project | Out-Null
    Assert-Success "Saving the connection string"
}

Push-Location $root
try {
    Write-Host "Restoring packages and building..."
    & dotnet tool restore
    Assert-Success "Restoring the tools"
    & dotnet build Quire.slnx
    Assert-Success "The build"
}
finally {
    Pop-Location
}

Write-Host "Trusting the local HTTPS certificate. Choose Yes if Windows asks."
& dotnet dev-certs https --trust

Write-Host ""
Write-Host "Ready. Start the shop with:"
Write-Host "    dotnet run --project src\Quire.Web"
Write-Host "Then open https://localhost:7240"
