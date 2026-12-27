# Prepara la traduccion al gallego a partir de TU copia del juego: game\galego.bin
# Lee el ejecutable y MOTOGP.DAT sin tocarlos. Las tablas estan en config\galego-*.txt
param([string]$Vista = '') # carpeta donde dejar las laminas rehechas en PNG, para repasarlas
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
Add-Type -Path "$PSScriptRoot\Galego.cs" -ReferencedAssemblies System.Drawing
$time = [Diagnostics.Stopwatch]::StartNew()

$tabla = @{}; $clave = $null
$lista = "$Root\config\galego-rotulos.txt" # opcional: sin ella se traducen los mensajes y los rotulos siguen en espanol
foreach ($l in $(if (Test-Path $lista) { [IO.File]::ReadAllLines($lista) })) {
    if ($l -match '^@(\S+)') { $clave = $matches[1]; $tabla[$clave] = @(); continue }
    if ($l -match '^(\d+),(\d+),(\d+),(\d+)(?:\+(\d+),(\d+),(\d+))? (\S+) ([lrc]) \| (.+?) \| (.+)$') { $tabla[$clave] += , $matches }
    elseif ($l -and $l[0] -ne '#') { throw "No entiendo esta linea: $l" }
}

$juego = New-Object Game "$Root\game\SCES_509.82", "$Root\game\MOTOGP.DAT"
$cambios = New-Object Changes; $sitios = @{}; $mensajes = 0
foreach ($p in $juego.Packs) {
    if ($p.Name -cnotmatch 'S$') { continue } # los paquetes en espanol acaban en S
    $d = $juego.Open($p)
    foreach ($q in $juego.Parts($p)) {
        if ($q.Name -eq 'pass1' -and $p.Name -like 'MsgArea*') {
            $viejo = New-Object byte[] $q.Size; [Array]::Copy($d, $q.Offset, $viejo, 0, $q.Size)
            $nuevo = [Messages]::Build($viejo, [IO.File]::ReadAllLines("$Root\config\galego-textos.txt"))
            $cambios.Add($q.Id, 0, $viejo, 0, $nuevo); $mensajes++; continue
        }
        foreach ($s in [Sheet]::Scan($p.Name, $d, $q.Offset, $q.Size)) {
            if ($tabla.ContainsKey($s.Key)) { if (-not $sitios[$s.Key]) { $sitios[$s.Key] = @() }; $sitios[$s.Key] += , @($s, $q.Id, ($s.PixelsAt - $q.Offset), $d) }
        }
    }
}

$rotulos = @()
foreach ($k in $tabla.Keys) {
    if (-not $sitios[$k]) { Write-Warning "La lamina $k no esta en el juego"; continue }
    foreach ($m in $tabla[$k]) {
        $x = New-Object Label; $x.S = $sitios[$k][0][0]; $x.R = New-Object Drawing.Rectangle ([int]$m[1]), ([int]$m[2]), ([int]$m[3]), ([int]$m[4])
        if ($null -ne $m[5]) { $x.R2 = New-Object Drawing.Rectangle ([int]$m[5]), ([int]$m[6]), ([int]$m[7]), ([int]$m[4]) }
        $x.Style = $m[8]; $x.Align = $m[9]; $x.Es = $m[10]; $x.Gl = $m[11]; $rotulos += $x
    }
}
foreach ($x in $rotulos) { [Composer]::Learn($x) }
foreach ($x in $rotulos) { if ($x.Gl -ne '=') { [Composer]::Write($x) } }
foreach ($k in $sitios.Keys) {
    $s = $sitios[$k][0][0]; $s.Load(); $nuevo = $s.Pack()
    foreach ($c in $sitios[$k]) { $cambios.Add($c[1], $c[2], $c[3], $c[0].PixelsAt, $nuevo) }
    if ($Vista) { $b = $s.Picture(1, [Drawing.Color]::FromArgb(90, 110, 150)); $b.Save((Join-Path $Vista "$k.png")); $b.Dispose() }
}
if ($Vista) { [IO.File]::WriteAllText((Join-Path $Vista 'rotulos.log'), [Composer]::Log.ToString()); [IO.File]::WriteAllText((Join-Path $Vista 'iguales.log'), [Messages]::Log) }
if ($mensajes -ne 1) { throw "Esperaba un archivo de mensajes y hay $mensajes" }
$n = $cambios.Save("$Root\game\galego.bin")
"{0} rotulos en {1} laminas, {2} mensajes ({3} bytes), {4} cambios en {5:0.0} MB, {6:0.0} s: game\galego.bin" -f $rotulos.Count, $sitios.Count, [Messages]::Count, [Messages]::Used, $n, ((Get-Item "$Root\game\galego.bin").Length / 1MB), $time.Elapsed.TotalSeconds