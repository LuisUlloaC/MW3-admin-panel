@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set ROOT=%~dp0
set BIN=%ROOT%bin
if not exist "%BIN%" mkdir "%BIN%"

set REFS=-r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll

rem Copia de respaldo para el .exe suelto (ver Json.ReadFileOrEmbedded). Si
rem borras data\maps.json o data\presets.json, csc.exe falla con
rem "error CS1566: Error reading resource file": esos dos archivos tienen
rem que existir siempre para poder compilar.
set DATARES=-resource:"%ROOT%data\maps.json",maps.json -resource:"%ROOT%data\presets.json",presets.json

echo [1/2] Compilando pruebas...
"%CSC%" -nologo -out:"%BIN%\MW3AdminPanel.Tests.exe" -target:exe %REFS% %DATARES% "%ROOT%src\Core\*.cs" "%ROOT%src\Tests\*.cs"
if errorlevel 1 goto :error

if not exist "%ROOT%src\Program.cs" goto :done

echo [2/2] Compilando aplicacion...
"%CSC%" -nologo -out:"%BIN%\MW3AdminPanel.exe" -target:winexe %REFS% %DATARES% -win32icon:"%ROOT%assets\icono.ico" "%ROOT%src\Core\*.cs" "%ROOT%src\Ui\*.cs" "%ROOT%src\Program.cs"
if errorlevel 1 goto :error

:done
echo.
echo COMPILACION OK
exit /b 0

:error
echo.
echo FALLO LA COMPILACION
exit /b 1
