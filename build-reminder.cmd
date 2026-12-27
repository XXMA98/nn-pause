@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto failed
if exist "NNPauseReminder.exe" goto exists
"%CSC%" /nologo /codepage:65001 /target:winexe /out:NNPauseReminder.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Reminder.cs
if errorlevel 1 goto failed
echo Built NNPauseReminder.exe. Double-click it to start the reminder.
popd
if /i not "%~1"=="--ci" pause
exit /b 0
:exists
echo NNPauseReminder.exe already exists. Build in a fresh folder.
goto stop
:failed
echo Build failed. Check the .NET Framework compiler and folder permissions.
:stop
popd
if /i not "%~1"=="--ci" pause
exit /b 1
