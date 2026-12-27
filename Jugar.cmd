@echo off
rem Abre el juego. La partida y los ajustes se guardan en la carpeta game.
start "MotoGP 3" /min /D "%~dp0game" "%~dp0build\game\ps2xRuntime\ps2EntryRunner.exe" "%~dp0game\SCES_509.82"
