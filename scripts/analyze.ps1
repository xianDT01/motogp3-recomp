# Analiza el ELF con Ghidra (sin interfaz) y exporta el TOML y el CSV para PS2Recomp.
# Requiere la extension ghidra-emotionengine-reloaded dentro de Ghidra\Ghidra\Extensions.
param([string]$Elf = 'SCES_509.82')

. "$PSScriptRoot\env.ps1"

$UserDir = "$Root\tmp\ghidra-user"
$Project = "$Root\analysis\ghidra"
New-Item -ItemType Directory -Force $UserDir, $Project, "$Root\analysis" | Out-Null

# Ghidra guarda ajustes y cache en APPDATA/LOCALAPPDATA: se redirigen al disco del repo.
$env:APPDATA      = $UserDir
$env:LOCALAPPDATA = $UserDir

& "$GhidraHome\support\analyzeHeadless.bat" $Project motogp3 `
    -import "$Root\game\$Elf" -overwrite `
    -processor 'r5900:LE:32:default' `
    -scriptPath "$Root\third_party\PS2Recomp\ps2xRecomp\tools\ghidra" `
    -postScript ExportPS2Functions.java "$Root\analysis\motogp3.toml" "$Root\analysis\motogp3_functions.csv"
exit $LASTEXITCODE
