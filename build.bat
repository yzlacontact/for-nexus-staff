@echo off
setlocal
rem Look for the game in the usual Steam folders.
set "GAME="
call :try "%ProgramFiles(x86)%\Steam\steamapps\common\My Garage"
for %%D in (C D E F G H) do (
  call :try "%%D:\SteamLibrary\steamapps\common\My Garage"
  call :try "%%D:\Steam\steamapps\common\My Garage"
  call :try "%%D:\Program Files\Steam\steamapps\common\My Garage"
)

:ask
if defined GAME goto found
echo.
echo Could not find My Garage. In Steam, right-click My Garage, choose Manage,
echo then Browse local files. Click the address bar at the top and copy it.
set "TYPED="
set /p "TYPED=Paste the folder here and press Enter: "
if not defined TYPED goto ask
set "TYPED=%TYPED:"=%"
call :try "%TYPED%"
goto ask

:found
echo Game found: "%GAME%"
set "MANAGED=%GAME%\My Garage_Data\Managed"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
cd /d "%~dp0"

if not exist "%GAME%\Mods\_SimplePartLoader.dll" (
  echo ModUtils not found: expected "%GAME%\Mods\_SimplePartLoader.dll"
  pause & exit /b 1
)

del refs.rsp 2>nul
for %%F in ("%MANAGED%\*.dll") do echo /r:"%%F">>refs.rsp
echo /r:"%GAME%\Mods\_SimplePartLoader.dll">>refs.rsp

echo Building the game mod...
"%CSC%" /noconfig /nostdlib+ /target:library /out:GarageModMenu.dll @refs.rsp ModMenu.cs Bridge.cs
if errorlevel 1 goto failed
copy /y GarageModMenu.dll "%GAME%\Mods\" >nul
if errorlevel 1 (
  echo Could not copy to the Mods folder. Close the game and run this again.
  pause & exit /b 1
)

echo Building the menu window...
"%CSC%" /target:winexe /win32icon:app.ico /resource:background.png,background.png /out:GarageMenu.exe MenuApp.cs
if errorlevel 1 goto failed

echo Packing the setup file...
"%CSC%" /target:winexe /win32icon:app.ico /resource:GarageModMenu.dll,GarageModMenu.dll /resource:GarageMenu.exe,menu.exe /resource:background.png,background.png /out:"Kronzie for My Garage Setup.exe" Setup.cs
if errorlevel 1 goto failed

echo Done. Share "Kronzie for My Garage Setup.exe" - it is the only file people need.
pause
exit /b 0

:failed
echo BUILD FAILED - copy the errors above and send them to me.
pause
exit /b 1

:try
if defined GAME exit /b
if exist "%~1\My Garage_Data\Managed\Assembly-CSharp.dll" set "GAME=%~1"
exit /b
