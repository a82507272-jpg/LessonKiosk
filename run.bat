@echo off
set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;%PATH%"
set "DOTNET_ROOT=%LOCALAPPDATA%\Microsoft\dotnet"
dotnet run --project src\LessonKiosk.App -- --dev %*
