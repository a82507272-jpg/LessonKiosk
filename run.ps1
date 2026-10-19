$env:Path = "$env:LOCALAPPDATA\Microsoft\dotnet;" + $env:Path
$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"
dotnet run --project src/LessonKiosk.App -- --dev @args
