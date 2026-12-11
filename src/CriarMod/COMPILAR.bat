@echo off
setlocal
cd /d "%~dp0"
rem ===== nome do .dll que vai pra pasta mods =====
set NOME=MeuMod

set JOGO=%~dp0..
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Nao achei o compilador do Windows ^(csc.exe do .NET Framework 4^).
  pause & exit /b 1
)
tasklist /FI "IMAGENAME eq BongoCat.exe" | find /I "BongoCat.exe" >nul && (
  echo Feche o Bongo Cat antes de compilar ^(o .dll fica travado com o jogo aberto^).
  pause & exit /b 1
)

> "%TEMP%\pawmod.rsp" echo /nologo /target:library /nostdlib+ /noconfig /optimize+ /nowarn:1701,1702 /out:"%JOGO%\mods\%NOME%.dll"
rem mscorlib completo (o do jogo vem cortado) + todas as outras .dll do jogo
>> "%TEMP%\pawmod.rsp" echo /r:"%JOGO%\BepInEx\libs_completas\mscorlib.dll"
for %%f in ("%JOGO%\BongoCat_Data\Managed\*.dll") do if /I not "%%~nxf"=="mscorlib.dll" >> "%TEMP%\pawmod.rsp" echo /r:"%%f"
>> "%TEMP%\pawmod.rsp" echo /r:"%JOGO%\BepInEx\core\BepInEx.dll"
>> "%TEMP%\pawmod.rsp" echo /r:"%JOGO%\BepInEx\core\0Harmony.dll"
>> "%TEMP%\pawmod.rsp" echo /r:"%JOGO%\BepInEx\plugins\PawLoader\PawLoader.dll"
for %%f in (*.cs) do >> "%TEMP%\pawmod.rsp" echo "%%~ff"

"%CSC%" @"%TEMP%\pawmod.rsp"
if errorlevel 1 (
  echo.
  echo Deu erro ao compilar. Leia as linhas acima ^(arquivo, linha e o problema^).
) else (
  echo.
  echo Pronto: mods\%NOME%.dll
)
pause
