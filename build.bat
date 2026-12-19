@echo off
rem Builds with the C# compiler that ships with Windows (.NET Framework 4). Nothing to install.
cd /d "%~dp0src"
if not exist ..\dist mkdir ..\dist
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /win32manifest:app.manifest /resource:gb_wmiacpi.mof,gb_wmiacpi.mof /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:..\dist\A16FanControl.exe App.cs Bios.cs Keyboard.cs Controls.cs MainForm.cs
