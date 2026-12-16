# Builds DesktopCleaner.exe with the C# compiler that ships with Windows (.NET Framework 4).
Set-Location $PSScriptRoot
if (-not (Test-Path app.ico)) { & powershell -NoProfile -ExecutionPolicy Bypass -File .\make-icon.ps1 }
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize `
    /win32icon:app.ico /resource:app.ico,app.ico /r:Microsoft.VisualBasic.dll `
    /out:DesktopCleaner.exe Strings.cs Core.cs MainUi.cs Dialogs.cs
