# De una ISO propia al juego listo para abrir. Todo se queda en esta carpeta.
#   scripts\preparar.ps1 "D:\ruta\MotoGP 3.iso"
# Se puede repetir: sigue por donde se quedo.
param([Parameter(Mandatory = $true)][string]$Iso, [int]$Jobs = 0)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$Root = Split-Path $PSScriptRoot -Parent
$Clock = [Diagnostics.Stopwatch]::StartNew()
function Say($text) { Write-Host ('[{0:mm\:ss}] {1}' -f $Clock.Elapsed, $text) }

# --- Lo que hace falta antes de empezar
if ($Root -match '[^\x21-\x7E]') { throw "La carpeta no puede llevar espacios ni acentos: $Root" }
if ($Root.Length -gt 60) { throw "La ruta de la carpeta es demasiado larga; usa algo como C:\motogp3: $Root" }
if (-not [Environment]::Is64BitOperatingSystem) { throw 'Hace falta Windows de 64 bits.' }
Add-Type -Namespace Win -Name Cpu -MemberDefinition '[DllImport("kernel32.dll")] public static extern bool IsProcessorFeaturePresent(uint f);'
if (-not [Win.Cpu]::IsProcessorFeaturePresent(40)) { throw 'El procesador no tiene AVX2 y el juego no podria arrancar.' }
if (-not (Test-Path -LiteralPath $Iso)) { throw "No encuentro la ISO: $Iso" }
$free = (Get-PSDrive (Split-Path $Root -Qualifier).TrimEnd(':')).Free / 1GB
if ($free -lt 15 -and -not (Test-Path "$Root\build\game")) { throw ('Hacen falta 15 GB libres y hay {0:0.0}.' -f $free) }
if ($Jobs -le 0) {
    # Cada compilacion a la vez pide cerca de 1 GB.
    $ram = [int]((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB)
    $Jobs = [Math]::Max(2, [Math]::Min([Environment]::ProcessorCount - 2, $ram - 4))
}
New-Item -ItemType Directory -Force "$Root\downloads", "$Root\tools", "$Root\tmp", "$Root\game" | Out-Null

# --- Archivos del juego
Add-Type @'
using System; using System.IO; using System.Text;
public static class IsoRoot {
  // Copia los archivos de la carpeta principal de una ISO 9660. Solo lee la ISO.
  public static int Extract(string iso, string to) {
    using (var s = File.OpenRead(iso)) {
      var v = new byte[2048]; s.Position = 16 * 2048; Fill(s, v, 2048);
      if (Encoding.ASCII.GetString(v, 1, 5) != "CD001") throw new Exception("No es una ISO de datos.");
      long at = BitConverter.ToUInt32(v, 156 + 2); int size = BitConverter.ToInt32(v, 156 + 10), n = 0;
      var d = new byte[size]; s.Position = at * 2048; Fill(s, d, size); var buf = new byte[1 << 20];
      for (int p = 0; p < size; ) {
        int len = d[p]; if (len == 0) { p = (p / 2048 + 1) * 2048; continue; }
        if ((d[p + 25] & 2) == 0) {
          string name = Encoding.ASCII.GetString(d, p + 33, d[p + 32]).Split(';')[0].TrimEnd('.');
          if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new Exception("Nombre raro en la ISO.");
          long left = BitConverter.ToUInt32(d, p + 10), from = BitConverter.ToUInt32(d, p + 2); string file = Path.Combine(to, name);
          if (!File.Exists(file) || new FileInfo(file).Length != left) {
            s.Position = from * 2048;
            using (var o = File.Create(file)) while (left > 0) { int k = (int)Math.Min(left, buf.Length); Fill(s, buf, k); o.Write(buf, 0, k); left -= k; }
          }
          n++;
        }
        p += len;
      }
      return n;
    }
  }
  static void Fill(Stream s, byte[] b, int n) { for (int g = 0; g < n; ) { int k = s.Read(b, g, n - g); if (k <= 0) throw new Exception("La ISO esta cortada."); g += k; } }
}
'@
Say 'Archivos del juego'
$n = [IsoRoot]::Extract((Resolve-Path -LiteralPath $Iso).ProviderPath, "$Root\game")
$elf = "$Root\game\SCES_509.82"
if (-not (Test-Path $elf)) { throw 'Esta ISO no es MotoGP 3 europeo (SCES_509.82). Las otras versiones no valen.' }
if ((Get-FileHash $elf -Algorithm SHA256).Hash -ne '97E3329BF37880B6A78C452BAE8C3EB2586DC9A5E76B2DD9505BAF1B31568B76') { throw 'El ejecutable del juego no es el original europeo: la ISO esta modificada o danada.' }
Say "  $n archivos"

# --- Herramientas, de sus paginas oficiales y con la huella comprobada
$gh = 'https://github.com'
$tools = @(
    @('llvm', 'llvm-mingw-20261215-ucrt-x86_64.zip', "$gh/mstorsjo/llvm-mingw/releases/download/20261215", '3A8A99A53BA23F48E8F9C41214E3170A97AEB1B0B7D9DD2EB4E2C514669A2797', 'llvm\*\bin\clang.exe'),
    @('cmake', 'cmake-4.5.2-windows-x86_64.zip', "$gh/Kitware/CMake/releases/download/v4.5.2", '146CB18047DB605762C0AC1297FC52236D6D03AC0B866A40BBD680534D96D01D', 'cmake\*\bin\cmake.exe'),
    @('ninja', 'ninja-win.zip', "$gh/ninja-build/ninja/releases/download/v1.13.2", '07FC8261B42B20E71D1720B39068C2E14FFCEE6396B76FB7A795FB460B78DC65', 'ninja\ninja.exe'),
    @('git', 'MinGit-2.56.1.2-64-bit.zip', "$gh/git-for-windows/git/releases/download/v2.56.1.windows.2", 'E9A9CAD9BE796C049D2BF709AADB728D85615011675B8E0C67548BDA66F30D28', 'git\cmd\git.exe'),
    @('jdk', 'OpenJDK25U-jdk_x64_windows_hotspot_25.0.5.1_2.zip', "$gh/adoptium/temurin25-binaries/releases/download/jdk-25.0.5.1%2B2", '849D380AB0A64D9098E7D3A2DE28BEB73841C3B255C8284F019CCD8748C5EB5B', 'jdk\jdk-*\bin\java.exe'),
    @('ghidra', 'ghidra_12.2_PUBLIC_20261016.zip', "$gh/NationalSecurityAgency/ghidra/releases/download/Ghidra_12.2_build", '2C2CD776DB3C1F6A097BA418922378AC3649CADD5E844A6F5F088AE628A7BE67', 'ghidra\ghidra_*\support\analyzeHeadless.bat'),
    @('ghidra\ghidra_12.2_PUBLIC\Ghidra\Extensions', 'ghidra_12.2_PUBLIC_20261029_ghidra-emotionengine-reloaded.zip', "$gh/chaoticgd/ghidra-emotionengine-reloaded/releases/download/v2.1.39", '68A5657C54252EBD6075EBEB26D7BDEC1881D18DA4D053F62D9A040CB1DE70C6', 'ghidra\ghidra_*\Ghidra\Extensions\ghidra-emotionengine-reloaded\extension.properties'),
    @('ffmpeg', 'ffmpeg-n8.1-latest-win64-lgpl-shared-8.1.zip', "$gh/BtbN/FFmpeg-Builds/releases/download/latest", '', 'ffmpeg\*\include\libavcodec\avcodec.h')
)
foreach ($t in $tools) {
    $dir, $file, $url, $hash, $proof = $t
    if (Test-Path "$Root\tools\$proof") { continue }
    $zip = "$Root\downloads\$file"
    if (-not $hash) {
        # Esta se renueva a menudo: la huella sale de la lista que publican al lado.
        $list = "$Root\downloads\ffmpeg.sha256"
        & curl.exe -sfL --retry 3 -o $list "$url/checksums.sha256"
        if ($LASTEXITCODE -ne 0) { throw 'No se pudo bajar la lista de huellas de FFmpeg.' }
        $hash = ([IO.File]::ReadAllLines($list) | Where-Object { $_.EndsWith($file) } | Select-Object -First 1) -split '\s+' | Select-Object -First 1
        if ($hash -notmatch '^[0-9a-fA-F]{64}$') { throw 'La lista de huellas de FFmpeg no trae este archivo.' }
    }
    if (-not ((Test-Path $zip) -and (Get-FileHash $zip -Algorithm SHA256).Hash -eq $hash)) {
        Say "Bajando $file"
        & curl.exe -fL --retry 3 --progress-bar -o "$zip.parte" "$url/$file"
        if ($LASTEXITCODE -ne 0) { throw "No se pudo bajar $url/$file" }
        if ((Get-FileHash "$zip.parte" -Algorithm SHA256).Hash -ne $hash) { throw "$file no coincide con su huella; vuelve a intentarlo." }
        Move-Item "$zip.parte" $zip -Force
    }
    Say "Descomprimiendo $file"
    New-Item -ItemType Directory -Force "$Root\tools\$dir" | Out-Null
    & "$env:SystemRoot\System32\tar.exe" -xf $zip -C "$Root\tools\$dir"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$Root\tools\$proof")) { throw "No se pudo descomprimir $file" }
}
if (-not (Test-Path "$Root\tools\gitconfig")) { [IO.File]::WriteAllText("$Root\tools\gitconfig", "[core]`n`tlongpaths = true`n`tautocrlf = false`n") }

# --- Pasos
function Step($text, $script, $more = @()) {
    $log = "$Root\tmp\preparar-$script.log"
    Say "$text (registro: tmp\preparar-$script.log)"
    $line = "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\$script.ps1`" $($more -join ' ')"
    $p = Start-Process powershell.exe -ArgumentList $line -NoNewWindow -PassThru -Wait -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    if ($p.ExitCode -ne 0) { Get-Content $log -Tail 15; Get-Content "$log.err" -Tail 5; throw "Fallo este paso: $text" }
}
Step 'Compilando PS2Recomp' 'build-ps2recomp' @('-Jobs', $Jobs)
if (-not ((Test-Path "$Root\analysis\motogp3.toml") -and (Test-Path "$Root\analysis\motogp3_functions.csv"))) { Step 'Analizando el juego con Ghidra' 'analyze' }
if (-not ((Test-Path "$Root\analysis\motogp3.toml") -and (Test-Path "$Root\analysis\motogp3_functions.csv"))) { throw 'Ghidra no dejo el resultado; mira tmp\preparar-analyze.log' }
Step 'Traduciendo el juego a C++' 'recompile'
Step 'Traduciendo los programas graficos' 'recompile-vu1'
Step 'Compilando el juego: es lo mas largo' 'build-game' @('-Jobs', $Jobs)
if (-not (Test-Path "$Root\build\game\ps2xRuntime\ps2EntryRunner.exe")) { throw 'No se creo el programa; mira tmp\preparar-build-game.log' }
Step 'Preparando el gallego' 'galego'
Say 'Listo. Abre el juego con Jugar.cmd'
