@echo off
rem Membangun EqWin.exe dengan compiler C# bawaan Windows. "build test" menjalankan tes.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set REFS=/r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll
set ICON=/win32icon:assets\EqWin.ico /resource:assets\EqWin.ico,EqWin.ico
if not exist bin mkdir bin
"%CSC%" /nologo /target:winexe /optimize+ /utf8output /codepage:65001 %REFS% /win32manifest:src\app.manifest /out:bin\EqWin.exe %ICON% src\AssemblyInfo.cs src\Core.cs src\Controls.cs src\Chrome.cs src\Motion.cs src\Spectrum.cs src\App.cs || exit /b 1
if "%1"=="test" (
  "%CSC%" /nologo /target:exe /codepage:65001 %REFS% /main:Tests /out:bin\Tests.exe /resource:assets\EqWin.ico,EqWin.ico src\AssemblyInfo.cs src\Core.cs src\Controls.cs src\Chrome.cs src\Motion.cs src\Spectrum.cs src\App.cs tests\Tests.cs || exit /b 1
  bin\Tests.exe %2 || exit /b 1
)
set APO=third_party\EqualizerAPO\EqualizerAPO-x64-1.4.2.exe
if not exist %APO% (echo Selesai: bin\EqWin.exe, tanpa installer karena %APO% tidak ada & exit /b 0)
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 %REFS% /win32manifest:setup\setup.manifest /out:bin\EqWinSetup.exe /win32icon:assets\EqWin.ico /resource:bin\EqWin.exe,EqWin.exe /resource:%APO%,EqualizerAPO-x64-1.4.2.exe /resource:docs\PANDUAN.md,README.md /resource:setup\NOTICE.txt,NOTICE.txt /resource:setup\EqualizerAPO-License.txt,EqualizerAPO-License.txt src\AssemblyInfo.cs src\Core.cs setup\Setup.cs || exit /b 1
echo Selesai: bin\EqWin.exe dan bin\EqWinSetup.exe
