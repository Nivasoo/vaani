@echo off
title Remove Vaani
echo This removes Vaani, its saved keys, memory and voice print from this laptop.
choice /m "Remove Vaani"
if errorlevel 2 exit /b
taskkill /f /im Vaani.exe >nul 2>&1
timeout /t 2 /nobreak >nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v Vaani /f >nul 2>&1
powershell -NoProfile -Command "Remove-Item ([Environment]::GetFolderPath('Desktop')+'\Vaani.lnk') -ErrorAction SilentlyContinue"
if exist "%ProgramFiles%\Vaani" powershell -NoProfile -Command "Start-Process cmd -Verb RunAs -Wait -ArgumentList '/c schtasks /delete /tn \"Vaani Helper\" /f & rmdir /s /q \"%ProgramFiles%\Vaani\"'"
rmdir /s /q "%APPDATA%\Vaani" 2>nul
rmdir /s /q "%LOCALAPPDATA%\Vaani" 2>nul
cd /d "%TEMP%"
echo Removed.
start "" /b cmd /c "timeout /t 1 /nobreak >nul & rmdir /s /q ""%LOCALAPPDATA%\Programs\Vaani"""
