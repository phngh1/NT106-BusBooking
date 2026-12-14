@echo off
cd /d "%~dp0"
echo [0/2] Dang tat tien trinh cu (neu co)...
taskkill /f /im BusBooking.Client.exe >nul 2>&1
taskkill /f /im BusBooking.Server.exe >nul 2>&1

echo [1/2] Dang khoi dong BusBooking.Server (Local - http://localhost:5000)...
start "BusBooking Server (Local)" cmd /k "dotnet run --project BusBooking.Server\BusBooking.Server.csproj --launch-profile http"

echo Cho Server khoi dong (5 giay)...
timeout /t 5 /nobreak >nul

echo [2/2] Dang khoi dong BusBooking.Client (Debug - ket noi Local)...
start "BusBooking Client (Debug)" cmd /c "dotnet run --project BusBooking.Client\BusBooking.Client.csproj -c Debug"
