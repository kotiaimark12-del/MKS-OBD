$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
if (Test-Path publish) { Remove-Item publish -Recurse -Force }
dotnet publish ObdScanner.csproj -c Release -r win-x64 --self-contained true -o publish
if ($LASTEXITCODE -ne 0) { throw "The app did not build. Fix the errors above first." }
$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Install Inno Setup first: winget install JRSoftware.InnoSetup" }
& $iscc installer\MKS-OBD.iss
if ($LASTEXITCODE -ne 0) { throw "The installer did not build." }
Write-Host "Done: installer\output\MKS-OBD-Setup.exe"
