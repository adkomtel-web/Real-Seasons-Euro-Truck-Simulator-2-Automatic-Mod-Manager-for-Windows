@echo off
rem Builds both programs with the C# compiler included in Windows (.NET Framework 4.x)
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%~dp0dist" mkdir "%~dp0dist"
pushd "%~dp0src\ets2"
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:icon.ico /out:"..\..\dist\Real Seasons - ETS2.exe" /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /resource:lang.txt,lang.txt /resource:header.txt,header.txt /resource:help.txt,help.txt /resource:adv.txt,adv.txt /resource:modes.txt,modes.txt /resource:seasons.txt,seasons.txt /resource:terms_pl.txt,terms_pl.txt /resource:terms_en.txt,terms_en.txt /resource:icon.png,icon.png App.cs SaveFile.cs
if errorlevel 1 (popd & pause & exit /b 1)
popd
pushd "%~dp0src\ats"
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:icon.ico /out:"..\..\dist\Real Seasons - ATS.exe" /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /resource:lang.txt,lang.txt /resource:header.txt,header.txt /resource:help.txt,help.txt /resource:adv.txt,adv.txt /resource:modes.txt,modes.txt /resource:seasons.txt,seasons.txt /resource:terms_pl.txt,terms_pl.txt /resource:terms_en.txt,terms_en.txt /resource:icon.png,icon.png App.cs SaveFile.cs
if errorlevel 1 (popd & pause & exit /b 1)
popd
echo Done. See the dist folder.
pause
