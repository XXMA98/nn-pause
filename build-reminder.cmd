@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto failed
if exist "NNPauseReminder.exe" goto exists
rem Serialize builds in this folder and never take over an existing lock.
mkdir "NNPauseReminder.build-lock" 2>nul || goto busy
if exist "NNPauseReminder.tmp" goto stale
if exist "NNPauseReminder.exe" goto collision
"%CSC%" /nologo /codepage:65001 /target:winexe /out:NNPauseReminder.tmp /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Reminder.cs
if errorlevel 1 goto compile_failed
rem REN refuses to overwrite an output created during compilation.
ren "NNPauseReminder.tmp" "NNPauseReminder.exe" || goto publish_failed
rmdir "NNPauseReminder.build-lock"
echo Built NNPauseReminder.exe. Double-click it to start the reminder.
popd
if /i not "%~1"=="--ci" pause
exit /b 0
:busy
echo Cannot reserve the build folder. Wait for other builds or extract a fresh copy.
goto stop
:stale
rmdir "NNPauseReminder.build-lock"
echo NNPauseReminder.tmp already exists. Build in a fresh folder.
goto stop
:compile_failed
rmdir "NNPauseReminder.build-lock"
goto failed
:publish_failed
rmdir "NNPauseReminder.build-lock"
echo Cannot publish the EXE. Check folder permissions or build in a fresh folder.
goto stop
:collision
rmdir "NNPauseReminder.build-lock"
:exists
echo NNPauseReminder.exe already exists. Build in a fresh folder.
goto stop
:failed
echo Build failed. Check the .NET Framework compiler and folder permissions.
:stop
popd
if /i not "%~1"=="--ci" pause
exit /b 1
