@echo off
setlocal
cd /d "%~dp0"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "WM=%WINDIR%\System32\WinMetadata"
if not exist "%FW%\csc.exe" (
  echo .NET Framework C# compiler not found.
  exit /b 1
)
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /out:QingjianOcr.exe /reference:"%FW%\System.dll" /reference:"%FW%\System.Core.dll" /reference:"%FW%\System.Windows.Forms.dll" /reference:"%FW%\System.Drawing.dll" /reference:"%FW%\System.Runtime.dll" /reference:"%FW%\System.Runtime.WindowsRuntime.dll" /reference:"%FW%\System.Runtime.InteropServices.WindowsRuntime.dll" /reference:"%FW%\System.Threading.Tasks.dll" /reference:"%FW%\System.Collections.dll" /reference:"%FW%\System.Runtime.InteropServices.dll" /reference:"%FW%\System.ObjectModel.dll" /reference:"%WM%\Windows.Foundation.winmd" /reference:"%WM%\Windows.Storage.winmd" /reference:"%WM%\Windows.Graphics.winmd" /reference:"%WM%\Windows.Media.winmd" /reference:"%WM%\Windows.Globalization.winmd" ScreenshotOcr.cs
if errorlevel 1 exit /b 1
echo Built QingjianOcr.exe
exit /b 0
