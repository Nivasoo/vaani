@echo off
title Vaani self test
echo Vaani will open and close Notepad, Calculator and Task Manager. Please do not touch the mouse for a minute.
start /wait "" "%LOCALAPPDATA%\Programs\Vaani\Vaani.exe" --selftest
copy /y "%LOCALAPPDATA%\Programs\Vaani\selftest.txt" "%~dp0selftest.txt" >nul
copy /y "%LOCALAPPDATA%\Programs\Vaani\log.txt" "%~dp0log.txt" >nul 2>&1
type "%~dp0selftest.txt"
timeout /t 15
