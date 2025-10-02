@echo off
REM install-service.bat
REM Windows Service Installation Script for Website Monitor Collector

echo Installing Website Monitor Collector as Windows Service...
echo.

REM Check if running as administrator
net session >nul 2>&1
if %errorLevel% == 0 (
    echo Running with administrative privileges. Continuing...
) else (
    echo ERROR: This script must be run as Administrator!
    echo Right-click and select "Run as administrator"
    pause
    exit /b 1
)

REM Check if Node.js is installed
node --version >nul 2>&1
if %errorLevel% == 0 (
    echo Node.js found: 
    node --version
) else (
    echo ERROR: Node.js is not installed or not in PATH!
    echo Please install Node.js 18+ from https://nodejs.org/
    pause
    exit /b 1
)

REM Check if we're in the correct directory
if not exist "monitor.js" (
    echo ERROR: monitor.js not found in current directory!
    echo Please run this script from the Collector folder.
    pause
    exit /b 1
)

REM Install node-windows globally if not already installed
echo Installing node-windows service manager...
npm install -g node-windows
if %errorLevel% neq 0 (
    echo ERROR: Failed to install node-windows
    pause
    exit /b 1
)

REM Install project dependencies
echo Installing project dependencies...
npm install
if %errorLevel% neq 0 (
    echo ERROR: Failed to install dependencies
    pause
    exit /b 1
)

REM Create service installation script
echo Creating service installer...
echo const Service = require('node-windows'^).Service; > install-service.js
echo const path = require('path'^); >> install-service.js
echo. >> install-service.js
echo // Create a new service object >> install-service.js
echo const svc = new Service(^{ >> install-service.js
echo   name: 'WebsiteMonitorCollector', >> install-service.js
echo   description: 'Website monitoring collector service - monitors uptime and performance for websites', >> install-service.js
echo   script: path.join(__dirname, 'monitor.js'^), >> install-service.js
echo   wait: 2, >> install-service.js
echo   grow: 0.5, >> install-service.js
echo   maxRestarts: 3, >> install-service.js
echo   nodeOptions: ['--max-old-space-size=256'] >> install-service.js
echo }^); >> install-service.js
echo. >> install-service.js
echo // Listen for install event >> install-service.js
echo svc.on('install', function(^)^{ >> install-service.js
echo   console.log('Website Monitor Collector service installed successfully!'^); >> install-service.js
echo   console.log('Starting service...'^); >> install-service.js
echo   svc.start(^); >> install-service.js
echo }^); >> install-service.js
echo. >> install-service.js
echo // Listen for start event >> install-service.js
echo svc.on('start', function(^)^{ >> install-service.js
echo   console.log('Website Monitor Collector service started successfully!'^); >> install-service.js
echo   console.log('Service is now monitoring websites every 5 minutes.'^); >> install-service.js
echo }^); >> install-service.js
echo. >> install-service.js
echo // Install the service >> install-service.js
echo console.log('Installing service...'^); >> install-service.js
echo svc.install(^); >> install-service.js

REM Run the service installation
echo Installing Windows service...
node install-service.js
if %errorLevel% neq 0 (
    echo ERROR: Failed to install service
    pause
    exit /b 1
)

REM Wait a moment for service to install
timeout /t 5 /nobreak >nul

REM Check if service was created
sc query WebsiteMonitorCollector >nul 2>&1
if %errorLevel__ == 0 (
    echo.
    echo ========================================
    echo SUCCESS: Service installed successfully!
    echo ========================================
    echo.
    echo Service Name: WebsiteMonitorCollector
    echo Service Description: Website monitoring collector service
    echo.
    echo The service will automatically:
    echo - Start when Windows boots
    echo - Monitor all 74 websites every 5 minutes
    echo - Store results in SQLite database
    echo - Restart automatically if it crashes
    echo.
    echo To manage the service:
    echo - Start: net start WebsiteMonitorCollector
    echo - Stop:  net stop WebsiteMonitorCollector
    echo - View status: sc query WebsiteMonitorCollector
    echo.
    echo Database location: %CD%\website_monitor.db
    echo Logs: Windows Event Viewer ^> Windows Logs ^> Application
    echo.
) else (
    echo ERROR: Service installation may have failed
    echo Check Windows Event Viewer for details
)

REM Clean up temporary file
if exist "install-service.js" del install-service.js

echo.
echo Installation complete. Press any key to exit...
pause >nul