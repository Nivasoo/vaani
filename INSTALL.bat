@echo off
title Vaani install
setlocal
cd /d "%~dp0"
set "NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "DEST=%LOCALAPPDATA%\Programs\Vaani"
set "ICON="
if exist vaani.ico set "ICON=/win32icon:vaani.ico"
if not exist "%NET%\csc.exe" echo .NET Framework 4.8 is missing. & pause & exit /b 1
if not exist "src\App.cs" echo Please extract the whole ZIP first, then run INSTALL again. & pause & exit /b 1
echo Getting the speech files, about 330 MB the first time...
powershell -NoProfile -ExecutionPolicy Bypass -File get-files.ps1
if errorlevel 1 echo Could not get the speech files. Check the internet and run INSTALL again. & pause & exit /b 1
taskkill /im Vaani.exe >nul 2>&1
timeout /t 2 /nobreak >nul
taskkill /f /im Vaani.exe >nul 2>&1
if not exist "%DEST%" mkdir "%DEST%"
echo Building Vaani on this laptop...
"%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe %ICON% /out:"%DEST%\Vaani.exe" /r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,System.Security.dll,System.Net.Http.dll,System.Management.dll /r:"%NET%\WPF\UIAutomationClient.dll" /r:"%NET%\WPF\UIAutomationTypes.dll" /r:"%NET%\WPF\WindowsBase.dll" src\*.cs > build-log.txt 2>&1
if errorlevel 1 type build-log.txt & echo. & echo Build failed. Please report build-log.txt. & pause & exit /b 1
"%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /out:"%DEST%\VaaniHelper.exe" helper\Helper.cs >> build-log.txt 2>&1
copy /y files\*.dll "%DEST%\" >nul && copy /y files\*.onnx "%DEST%\" >nul && copy /y files\hindi-tokens.txt "%DEST%\" >nul || (echo Could not copy the files. & pause & exit /b 1)
if not exist "%DEST%\voice" mkdir "%DEST%\voice"
copy /y files\voice\*.* "%DEST%\voice\" >nul
if not exist "%DEST%\skills" mkdir "%DEST%\skills"
copy /y skills\*.md "%DEST%\skills\" >nul
for %%F in (UNINSTALL.bat ADMIN-HELPER.bat THIRD-PARTY.txt README.txt) do copy /y %%F "%DEST%\" >nul
powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop')+'\Vaani.lnk');$s.TargetPath='%DEST%\Vaani.exe';$s.WorkingDirectory='%DEST%';$s.Save()"
echo Done. Vaani is on your Desktop.
start "" "%DEST%\Vaani.exe"
timeout /t 4 >nul
