@echo off
rem Builds with the C# compiler that ships with Windows (.NET Framework 4). Nothing to install.
cd /d "%~dp0src"
if not exist ..\dist mkdir ..\dist
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /win32manifest:app.manifest /platform:x64 /resource:gb_wmiacpi.mof,gb_wmiacpi.mof /resource:boost.mof,boost.mof /resource:modules\LpcACPIEC.bin,LpcACPIEC.bin /resource:modules\IntelMSR.bin,IntelMSR.bin /resource:modules\IntelMCHBAR.bin,IntelMCHBAR.bin /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:..\dist\A16FanControl.exe App.cs Bios.cs Keyboard.cs Hardware.cs Nvidia.cs Engine.cs PowerPlan.cs Controls.cs GameUi.cs CpuPages.cs MainForm.cs
