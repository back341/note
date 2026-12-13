@echo off
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "WPF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF"
if not exist "%WPF%\PresentationFramework.dll" set "WPF=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\WPF"
if not exist "%CSC%" (
    echo [ERROR] .NET Framework 4.x C# compiler not found.
    exit /b 1
)
if not exist "%WPF%\PresentationFramework.dll" (
    echo [ERROR] WPF runtime not found.
    exit /b 1
)

echo Building ...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:app.ico /win32manifest:app.manifest /out:"DeskNote.build.exe" /r:"%WPF%\PresentationFramework.dll" /r:"%WPF%\PresentationCore.dll" /r:"%WPF%\WindowsBase.dll" /r:System.Xaml.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll DesktopNote.cs
if errorlevel 1 (
    echo [ERROR] Build failed.
    exit /b 1
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$n=[string][char]0x684C+[char]0x9762+[char]0x4FBF+[char]0x7B7E+'.exe'; if (Test-Path -LiteralPath $n) { Remove-Item -LiteralPath $n -Force -ErrorAction Stop }; Move-Item -LiteralPath 'DeskNote.build.exe' -Destination $n -Force -ErrorAction Stop; Write-Host ('Built: ' + (Join-Path (Get-Location) $n))"
if errorlevel 1 (
    echo [ERROR] Could not create the final exe. Close the running app and try again.
    exit /b 1
)

echo Building launcher ...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:app.ico /win32manifest:app.manifest /out:"Launcher.build.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll Launcher.cs
if errorlevel 1 (
    echo [ERROR] Launcher build failed.
    exit /b 1
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$n=[string][char]0x542F+[char]0x52A8+[char]0x4FBF+[char]0x7B7E+'.exe'; if (Test-Path -LiteralPath $n) { Remove-Item -LiteralPath $n -Force -ErrorAction Stop }; Move-Item -LiteralPath 'Launcher.build.exe' -Destination $n -Force -ErrorAction Stop; Write-Host ('Built: ' + (Join-Path (Get-Location) $n))"
if errorlevel 1 (
    echo [ERROR] Could not create the launcher exe.
    exit /b 1
)

exit /b 0
