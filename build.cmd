@echo off
rem Builds Coconet Free with the compiler that ships with Windows. Nothing is downloaded.
cd /d "%~dp0"
set FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set WM=%WINDIR%\System32\WinMetadata
"%FX%\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /nowarn:0649,0219,0414,0618,0429 "/out:Coconet Free.exe" /win32icon:FischMacro.ico /resource:FischMacro.ico,icon ^
 /r:"%WM%\Windows.Media.winmd" /r:"%WM%\Windows.Graphics.winmd" /r:"%WM%\Windows.Foundation.winmd" /r:"%WM%\Windows.Storage.winmd" /r:"%WM%\Windows.Globalization.winmd" ^
 /r:"%FX%\System.Runtime.WindowsRuntime.dll" /r:"%FX%\System.Runtime.dll" /r:"%FX%\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"%FX%\System.IO.Compression.dll" ^
 /r:"%FX%\WPF\PresentationFramework.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\UIAutomationTypes.dll" /r:"%FX%\System.Xaml.dll" ^
 FischMacro.cs MiniGames.cs Rods.cs Look.cs Window.cs Shop.cs Update.cs Harpoon.cs Spear.cs Fish.cs Setup.cs