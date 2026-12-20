@echo off
rem COMPANY PERFORMANCE PREDICTION (MPAI-CUI CPP V2.1), console. Runs the Controller as a program of its own and the User Agent against it, for the folder given. The folder has one file
rem for each Data Type of the company, named as its schema: FinancialDescriptors.json, GovernanceDescriptors.json and, optionally, ClimateRiskDescriptors.json, CyberRiskDescriptors.json,
rem SecondaryRiskStatements.json:
rem     Cui.bat Samples\distressed [--horizon 24] [--json result.json]
rem Build once:  dotnet build Controller\CuiController.csproj  and  dotnet build Ua\CuiUa.csproj
set HERE=%~dp0
set DATA=
if exist "%~1\FinancialDescriptors.json" set DATA=%DATA% --financial "%~1\FinancialDescriptors.json"
if exist "%~1\GovernanceDescriptors.json" set DATA=%DATA% --governance "%~1\GovernanceDescriptors.json"
if exist "%~1\ClimateRiskDescriptors.json" set DATA=%DATA% --climate "%~1\ClimateRiskDescriptors.json"
if exist "%~1\CyberRiskDescriptors.json" set DATA=%DATA% --cyber "%~1\CyberRiskDescriptors.json"
if exist "%~1\SecondaryRiskStatements.json" set DATA=%DATA% --secondary "%~1\SecondaryRiskStatements.json"
set PORT=5061
start "CuiController" /min dotnet "%HERE%Controller\bin\Debug\net10.0\CuiController.dll" --listen http://127.0.0.1:%PORT% --model "%HERE%..\..\..\AIMs\CUI\V2.1\Models\FinancialDefault-Polish5y.json"
timeout /t 8 /nobreak >nul
dotnet "%HERE%Ua\bin\Debug\net10.0\CuiUa.dll" %DATA% %2 %3 %4 %5 %6 %7 --controller http://127.0.0.1:%PORT%
taskkill /fi "WINDOWTITLE eq CuiController*" /f >nul 2>&1
