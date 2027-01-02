@echo off
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo csc.exe not found. Install .NET Framework 4.
  exit /b 1
)
"%CSC%" /nologo /t:winexe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /out:ShunChuan.exe Windows\Sender.cs Windows\QR.cs Windows\Album.cs Windows\VideoDates.cs
if errorlevel 1 exit /b 1
echo Built ShunChuan.exe
