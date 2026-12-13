@echo off
rem Runs run-next-issue.sh from Command Prompt. Takes the same options, for example --check.
setlocal
set "GITBASH=%ProgramFiles%\Git\bin\bash.exe"
if not exist "%GITBASH%" (
  echo ERROR: Git Bash was not found at "%GITBASH%".
  exit /b 1
)
set "SCRIPT=%~dp0run-next-issue.sh"
set "SCRIPT=%SCRIPT:\=/%"
"%GITBASH%" -l "%SCRIPT%" %*
exit /b %ERRORLEVEL%
