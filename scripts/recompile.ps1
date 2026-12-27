# ELF -> C++. Une los nombres del SDK que detecta ps2_analyzer con el mapa de Ghidra,
# recompila en una carpeta temporal y copia a generated\ solo lo que haya cambiado.
param([string[]]$NoStub = @())   # nombres que NO deben sustituirse por el runtime

. "$PSScriptRoot\env.ps1"
$ErrorActionPreference = 'Continue'
$Tools = "$Root\build\ps2recomp"
$Elf   = "$Root\game\SCES_509.82"
$Utf8  = New-Object Text.UTF8Encoding $false

function Get-Stubs($file) {
    $m = [regex]::Match([IO.File]::ReadAllText($file), '(?ms)^stubs\s*=\s*\[(.*?)^?\]')
    [regex]::Matches($m.Groups[1].Value, '"(\w+)@0x([0-9A-Fa-f]+)"') |
        ForEach-Object { [pscustomobject]@{ Name = $_.Groups[1].Value; Addr = [Convert]::ToUInt32($_.Groups[2].Value, 16) } }
}

& "$Tools\ps2xAnalyzer\ps2_analyzer.exe" $Elf "$Root\analysis\analyzer.toml" *> "$Root\tmp\analyzer.log"
if ($LASTEXITCODE -ne 0) { throw 'ps2_analyzer fallo' }

$map = @{}
foreach ($s in Get-Stubs "$Root\analysis\motogp3.toml")  { $map[$s.Addr] = $s.Name }
foreach ($s in Get-Stubs "$Root\analysis\analyzer.toml") { $map[$s.Addr] = $s.Name }
foreach ($line in [IO.File]::ReadLines("$Root\config\stubs-extra.txt")) {
    if ($line -match '^(\w+)@0x([0-9A-Fa-f]+)') { $map[[Convert]::ToUInt32($Matches[2], 16)] = $Matches[1] }
    elseif ($line -match '^-0x([0-9A-Fa-f]+)')  { $map.Remove([Convert]::ToUInt32($Matches[1], 16)) }
}
foreach ($a in @($map.Keys)) { if ($NoStub -contains $map[$a]) { $map.Remove($a) } }

Add-Type -Path "$PSScriptRoot\FunctionGaps.cs"
$Csv = "$Root\analysis\motogp3_functions.full.csv"
[FunctionGaps]::Run("$Root\analysis\motogp3_functions.csv", $Elf, $Csv)

# Modulos de codigo de los modos de carrera (tamanos: la tabla que el juego rellena en 0x100488).
$ov = "$Root\tmp\overlays"
if (Test-Path $ov) { [IO.Directory]::Delete($ov, $true) }
New-Item -ItemType Directory -Force $ov | Out-Null
Add-Type -Path "$PSScriptRoot\Overlays.cs"
$sizes = 0x7000, 0x4800, 0xA000, 0xC000, 0x8800, 0x5800, 0x4800, 0x6000, 0x6000, 0x7000, 0x5800, 0x8000
[Overlays]::Extract("$Root\game\MOTOGP.DAT", $sizes, $ov) | Out-Null
[Overlays]::AddTargets($ov, $sizes.Count, $Csv, 0x100000, 0x31B800)

$starts = @{}
Import-Csv $Csv | ForEach-Object { $starts[[Convert]::ToUInt32($_.Start, 16)] = 1 }
$missing = $map.Keys | Where-Object { -not $starts.ContainsKey($_) } | ForEach-Object { '{0}@0x{1:X8}' -f $map[$_], $_ }
"stubs: $($map.Count); sin limite de funcion en Ghidra: $(@($missing).Count) $($missing -join ' ')"

$list = ($map.Keys | Sort-Object | ForEach-Object { '  "{0}@0x{1:X8}",' -f $map[$_], $_ }) -join "`n"
$new  = "$Root\tmp\generated-new"
$slash = $new -replace '\\', '/'
$toml = [IO.File]::ReadAllText("$Root\analysis\motogp3.toml")
$toml = [regex]::Replace($toml, '(?ms)^stubs\s*=\s*\[.*?^\]', "stubs = [`n$list`n]")
$toml = [regex]::Replace($toml, '(?m)^output = .*$', "output = `"$slash`"")
$toml = [regex]::Replace($toml, '(?m)^ghidra_output = .*$', "ghidra_output = `"$($Csv -replace '\\', '/')`"")
[IO.File]::WriteAllText("$Root\analysis\motogp3.build.toml", $toml, $Utf8)

if (Test-Path $new) { [IO.Directory]::Delete($new, $true) }
New-Item -ItemType Directory -Force $new, "$Root\generated" | Out-Null
& "$Tools\ps2xRecomp\ps2_recomp.exe" "$Root\analysis\motogp3.build.toml" *> "$Root\tmp\recomp.log"
if ($LASTEXITCODE -ne 0) { throw 'ps2_recomp fallo; ver tmp\recomp.log' }

# Modulos de los modos de carrera.
foreach ($i in 0..($sizes.Count - 1)) {
    $name = 'ov{0:00}' -f $i; $o = $ov -replace '\\', '/'
    [IO.File]::WriteAllText("$ov\$name.csv", "Name,Start,End,Size`r`n")
    [FunctionGaps]::Run("$ov\$name.csv", "$ov\$name.elf", "$ov\$name.csv") | Out-Null
    [Overlays]::Finish("$ov\$name.elf", "$ov\$name.csv", $name)
    New-Item -ItemType Directory -Force "$ov\$name" | Out-Null
    [IO.File]::WriteAllText("$ov\$name.toml", @"
[general]
input = "$o/$name.elf"
output = "$o/$name"
ghidra_output = "$o/$name.csv"
single_file_output = false
patch_syscalls = false
patch_cop0 = true
patch_cache = true
stubs = []
untracked_stubs = []
skip = []
"@, $Utf8)
    & "$Tools\ps2xRecomp\ps2_recomp.exe" "$ov\$name.toml" *> "$ov\$name.log"
    if ($LASTEXITCODE -ne 0) { throw "ps2_recomp fallo; ver tmp\overlays\$name.log" }
}
[Overlays]::Merge($ov, $sizes.Count, $new)

Add-Type @'
using System; using System.IO; using System.Collections.Generic; using System.Threading; using System.Threading.Tasks;
public static class TreeSync {
  static bool Same(string a, string b) {
    if (!File.Exists(b) || new FileInfo(a).Length != new FileInfo(b).Length) return false;
    byte[] x = File.ReadAllBytes(a), y = File.ReadAllBytes(b);
    for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
    return true;
  }
  public static string Run(string src, string dst) {
    int changed = 0, removed = 0; var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var files = Directory.GetFiles(src);
    foreach (var f in files) keep.Add(Path.GetFileName(f));
    Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 8 }, f => {
      var t = Path.Combine(dst, Path.GetFileName(f));
      if (!Same(f, t)) { File.Copy(f, t, true); File.SetLastWriteTimeUtc(t, DateTime.UtcNow); Interlocked.Increment(ref changed); }
    });
    foreach (var f in Directory.GetFiles(dst)) if (!keep.Contains(Path.GetFileName(f))) { File.Delete(f); removed++; }
    return files.Length + " archivos; cambiados " + changed + "; retirados " + removed;
  }
}
'@
[TreeSync]::Run($new, "$Root\generated")
[IO.Directory]::Delete($new, $true)
