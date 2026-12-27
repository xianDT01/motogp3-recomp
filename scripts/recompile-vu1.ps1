# Traduce los microprogramas de la VU1 y la VU0 que hay en el ejecutable del juego a C++ (generated-vu1\).
. "$PSScriptRoot\env.ps1"
$Tool = "$Root\tools\bin\vu1recomp.exe"
$Out  = "$Root\generated-vu1"
New-Item -ItemType Directory -Force $Out, (Split-Path $Tool) | Out-Null
clang++ -std=c++20 -O1 -Wall "$Root\vu1recomp\vu1recomp.cpp" -o $Tool
if ($LASTEXITCODE -ne 0) { exit 1 }
# Los microprogramas empiezan pasado 0x200000 en el ejecutable; el de 0x20c5dc es el de la VU0.
& $Tool "$Root\game\SCES_509.82" $Out 0x200000 0x20c5dc
exit $LASTEXITCODE