@echo off
setlocal
cd /d "%~dp0.."
set "F=%windir%\Microsoft.NET\Framework64\v4.0.30319"
set "M=%windir%\System32\WinMetadata"
"%F%\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:exe /out:tests\window.exe /lib:"%F%\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll /r:"%M%\Windows.Foundation.winmd","%M%\Windows.Data.winmd","%M%\Windows.Storage.winmd","%M%\Windows.Graphics.winmd" tests\WindowTest.cs
exit /b %errorlevel%



