@echo off
setlocal
cd /d "%~dp0"
set "F=%windir%\Microsoft.NET\Framework64\v4.0.30319"
set "M=%windir%\System32\WinMetadata"
"%F%\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe /win32icon:assets\app.ico /resource:src\Main.xaml,Main.xaml /resource:assets\app.ico,app.ico /out:PDFtoImgs.exe /lib:"%F%\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll /r:"%M%\Windows.Foundation.winmd","%M%\Windows.Data.winmd","%M%\Windows.Storage.winmd","%M%\Windows.Graphics.winmd" src\*.cs
exit /b %errorlevel%

