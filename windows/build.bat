@echo off
rem Builds "Gloomy Cursor.exe" in this folder. Needs nothing: the compiler comes with Windows 10 and 11.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set REFS=/r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll
"%CSC%" /nologo /optimize+ /target:winexe %REFS% /out:"%TEMP%\bear-icon.exe" Rig.cs Clips.cs Controller.cs App.cs Sheet.cs || exit /b 1
start "" /wait "%TEMP%\bear-icon.exe" --icon "%TEMP%\bear.ico"
"%CSC%" /nologo /optimize+ /target:winexe /win32icon:"%TEMP%\bear.ico" %REFS% /out:"Gloomy Cursor.exe" Rig.cs Clips.cs Controller.cs App.cs Sheet.cs || exit /b 1
del "%TEMP%\bear-icon.exe" "%TEMP%\bear.ico"
echo Ready: Gloomy Cursor.exe
