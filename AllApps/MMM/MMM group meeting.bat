@echo off
call "%~dp0..\_support\_settings.bat"
rem A GROUP'S MEETING in the MMM world: the people of the group are taken from AllApps\MMM\Registry\people.json and each is sent an email, through Outlook, with their personal link. See AllApps\_support\Run-Meeting.ps1.
rem   ask   shows who will be mailed and waits for your yes (the default);  draft  saves the emails in Outlook as drafts, nothing is sent;  send  sends without asking;  none  no emails.
set GROUP=MMM
set /p GROUP=Group (Enter for MMM): 
set WHEN=
set /p WHEN=When, as the emails say it (for example Thursday 29 October, 17:00): 
set MAILMODE=ask
set /p MAILMODE=Emails - ask, draft, send or none (Enter for ask): 
if "%GROUP%"=="" set GROUP=MMM
if "%MAILMODE%"=="" set MAILMODE=ask
rem SPOKEN: speech recognition (Whisper), the language model (Ollama) and the voices; WRITTEN: none of them, the participants write their requests to the Secretary.
rem (MMM_VERSION, not VERSION: MSBuild takes the variables of the environment as properties, and VERSION=spoken made the build of the server fail in its restore)
set MMM_VERSION=spoken
set /p MMM_VERSION=Spoken or written (Enter for spoken): 
set WRITTEN=
if /i "%MMM_VERSION%"=="written" set WRITTEN=-Written
if /i "%MMM_VERSION%"=="w" set WRITTEN=-Written
call "%~dp0Run\Run-Meeting.bat" -Group %GROUP% -When "%WHEN%" -Mail %MAILMODE% %WRITTEN%
pause
