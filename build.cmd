@echo off

:cleanup
if not exist build mkdir build
del /s /f /q build\*

if not exist build\dist mkdir build\dist

:build
dotnet build Kyrodan.HiDriveSdk.sln -c Release -fl -flp:logfile=build\build.log
if %errorlevel% NEQ 0 goto error

:test
dotnet test src\Kyrodan.HiDrive.Tests -c Release --no-build
if %errorlevel% NEQ 0 goto error


:package
dotnet pack src\Kyrodan.HiDrive -c Release --no-build -o build\dist
if %errorlevel% NEQ 0 goto error



:final
goto end

:error
echo !
echo !
echo !
echo Fehler im Buildvorgang
echo !
echo !
echo !


:end
pause
