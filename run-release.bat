@echo off
cd /d "%~dp0"
echo Dang khoi dong BusBooking.Client (Release - ket noi Azure)...
dotnet run --project BusBooking.Client\BusBooking.Client.csproj -c Release
if errorlevel 1 (
    echo.
    echo Co loi khi chay Release. Nhan phim bat ky de dong...
    pause >nul
)
