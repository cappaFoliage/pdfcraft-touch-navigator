$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'No .NET Framework x64 compiler found.' }
New-Item -ItemType Directory -Force -Path 'dist' | Out-Null
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:dist\PdfCraftTouchNavigator.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll src\Navigator.cs
if ($LASTEXITCODE -ne 0) { throw 'Navigator compilation failed.' }
& (Join-Path $PSScriptRoot 'build-msi.ps1')
Write-Host 'Done: dist\PDFCraft-TouchNavigator-1.1.0.msi'
