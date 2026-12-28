# Builds MeoCursor.exe with the C# compiler that ships with Windows (no SDK needed).
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force "$PSScriptRoot\bin" | Out-Null
& $csc /nologo /target:winexe /optimize+ /unsafe /platform:x64 /codepage:65001 /warn:4 `
    "/out:$PSScriptRoot\bin\MeoCursor.exe" "/win32manifest:$PSScriptRoot\src\app.manifest" "/win32icon:$PSScriptRoot\src\app.ico" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { exit 1 }
Write-Host "OK: $PSScriptRoot\bin\MeoCursor.exe"
