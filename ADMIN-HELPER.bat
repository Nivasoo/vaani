@echo off
rem Run as administrator, once. Lets Vaani close, minimize and maximize programs that run as administrator, such as Task Manager.
rem The helper goes to Program Files, where only an administrator can change it. See helper\Helper.cs for all it can do.
net session >nul 2>&1 || (echo Please run this as administrator. & pause & exit /b 1)
if not exist "%~dp0VaaniHelper.exe" exit /b 1
if not exist "%ProgramFiles%\Vaani" mkdir "%ProgramFiles%\Vaani"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$x=\"$env:ProgramFiles\Vaani\VaaniHelper.exe\"; Copy-Item '%~dp0VaaniHelper.exe' $x -Force; $a=New-ScheduledTaskAction -Execute $x; $p=New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Highest; $s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 1); Register-ScheduledTask -TaskName 'Vaani Helper' -Action $a -Principal $p -Settings $s -Force | Out-Null"
