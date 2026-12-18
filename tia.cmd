@echo off
setlocal
set "ROOT=%~dp0"
for %%V in (21 20 19 18 17) do (
    if exist "%ROOT%runtime\v%%V\TiaMcpServer.exe" (
        "%ROOT%runtime\v%%V\TiaMcpServer.exe" %*
        exit /b %ERRORLEVEL%
    )
)
echo [AutoTIA] TiaMcpServer.exe nao encontrado em runtime\v21..v17. Execute build-all.ps1 no Windows. 1>&2
exit /b 1
