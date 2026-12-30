@echo off
dotnet run --project "%~dp0DailyAssistant.csproj" --verbosity quiet -- %*
