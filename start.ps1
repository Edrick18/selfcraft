# Selfcraft starten
#   .\start.ps1            Spiel bauen und starten
#   .\start.ps1 -Editor    Godot-Editor öffnen
#   .\start.ps1 -Server    eigenen Server starten (Einstellungen in server-data\serverconfig.json)
#   .\start.ps1 -Tests     automatische Tests
#   .\start.ps1 -Exe       Ordner zum Doppelklicken bauen: build\Selfcraft\Selfcraft.exe (anderer Ort mit -ExeDir).
#                          Er hat eine eigene Kopie von allem, also läuft er weiter, während hier gebaut wird, und auch auf
#                          Rechnern ohne Godot und .NET. Mit -Zip entsteht daneben Selfcraft-Windows.zip zum Weitergeben.
#   .\start.ps1 -Probe     Probelauf mit Fenster (Fotos und Ergebnis in _shots\probe-<Zeit> oder -ProbeDir)
#                          -Only Schritt1,Schritt2 lässt nur diese Schritte laufen.
#                          Das Fenster öffnet sich auf dem zweiten Bildschirm, ohne Fokus, ohne Ton und ohne die Maus einzufangen.
param(
    [switch]$Editor,
    [switch]$Server,
    [switch]$Tests,
    [switch]$Exe,
    [string]$ExeDir,
    [switch]$Zip,
    [switch]$Probe,
    [string]$ProbeDir,
    [string]$Only
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$godotDir = Join-Path $env:USERPROFILE 'Downloads\Godot_v4.7_mono\Godot_v4.7-stable_mono_win64'
$godot = Join-Path $godotDir 'Godot_v4.7-stable_mono_win64.exe'
$godotConsole = Join-Path $godotDir 'Godot_v4.7-stable_mono_win64_console.exe'

if ($Tests) {
    dotnet run --project "$root\tests\Selfcraft.Tests" -c Release
    exit $LASTEXITCODE
}

if ($Server) {
    dotnet run --project "$root\src\Selfcraft.Server" -c Release -- "$root\server-data"
    exit $LASTEXITCODE
}

if (-not (Test-Path $godot)) {
    Write-Host "Godot 4.7 (.NET) nicht gefunden unter $godotDir" -ForegroundColor Red
    exit 1
}

if ($Editor) {
    & $godot --path $root -e
    exit 0
}

dotnet build "$root\Selfcraft.csproj" -nologo -v q
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if ($Exe) {
    $out = if ($ExeDir) { $ExeDir } else { Join-Path $root 'build\Selfcraft' }
    $engine = Join-Path $out 'laufzeit\Selfcraft-Spiel.exe'
    if (Get-Process 'Selfcraft-Spiel' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $engine }) {
        Write-Host 'Das Spiel aus diesem Ordner ist noch offen. Bitte erst beenden, dann noch einmal.' -ForegroundColor Red
        exit 1
    }
    $build = '.godot\mono\temp\bin\Debug'
    # .NET in der Fassung, für die das Spiel gebaut ist
    $net = Join-Path $env:ProgramFiles 'dotnet'
    $version = Get-ChildItem "$net\shared\Microsoft.NETCore.App" -Directory -Filter '10.0.*' | Sort-Object { [version]$_.Name } | Select-Object -Last 1 -ExpandProperty Name
    foreach ($part in @(
            @("$root\$build", "$out\spiel\$build"),
            @("$godotDir\GodotSharp\Api\Debug", "$out\laufzeit\GodotSharp\Api\Debug"),
            @("$net\host\fxr\$version", "$out\laufzeit\dotnet\host\fxr\$version"),
            @("$net\shared\Microsoft.NETCore.App\$version", "$out\laufzeit\dotnet\shared\Microsoft.NETCore.App\$version"))) {
        robocopy $part[0] $part[1] /MIR /XF *.pdb /NJH /NJS /NDL /NFL /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { Write-Host "Kopieren nach $($part[1]) ging nicht." -ForegroundColor Red; exit 1 }
    }
    # Klänge und Musik: Das Spiel liest sie als Dateien; woher sie kommen (quellen), steht nur im Quelltext
    robocopy "$root\sounds" "$out\spiel\sounds" *.ogg .gdignore /MIR /XD quellen /NJH /NJS /NDL /NFL /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Write-Host "Kopieren der Klangdateien ging nicht." -ForegroundColor Red; exit 1 }
    robocopy "$root\music" "$out\spiel\music" *.ogg .gdignore /MIR /XD quellen /NJH /NJS /NDL /NFL /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Write-Host "Kopieren der Musik ging nicht." -ForegroundColor Red; exit 1 }
    # Statt der Quelltexte leere Dateien, wie beim Export von Godot: Es sucht zu jeder Klasse ihre Datei, liest sie aber nicht
    if (Test-Path "$out\spiel\game") { Remove-Item "$out\spiel\game" -Recurse -Force }
    foreach ($source in Get-ChildItem "$root\game" -Recurse -Filter *.cs) {
        $place = "$out\spiel" + $source.FullName.Substring($root.Length)
        [IO.Directory]::CreateDirectory((Split-Path $place)) | Out-Null
        [IO.File]::WriteAllText($place, ' ')
    }
    foreach ($file in 'project.godot', 'icon.png', 'icon.ico', 'game\Main.tscn') { Copy-Item "$root\$file" "$out\spiel\$file" -Force }
    foreach ($file in 'LICENSE.txt', 'ThirdPartyNotices.txt') { Copy-Item "$net\$file" "$out\laufzeit\dotnet\$file" -Force }
    Copy-Item "$root\start\Lies mich.txt", "$root\start\Read me.txt", "$root\start\Lizenzen.txt" $out -Force
    if (-not (Test-Path $engine) -or (Get-Item $engine).Length -ne (Get-Item $godot).Length) { Copy-Item $godot $engine -Force }
    # Der Editor von Godot soll die Kopie im Projektordner nicht mit einlesen
    Set-Content -Path (Join-Path $out '.gdignore') -Value '' -Encoding ascii
    # Der C#-Übersetzer, den Windows mitbringt: So entsteht eine einzelne kleine Datei mit Symbol
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /target:winexe /optimize+ /codepage:65001 "/win32icon:$root\icon.ico" /reference:System.Windows.Forms.dll "/out:$out\Selfcraft.exe" "$root\start\Starter.cs"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "Fertig: $out\Selfcraft.exe"
    if ($Zip) {
        $file = Join-Path (Split-Path $out) 'Selfcraft-Windows.zip'
        if (Test-Path $file) { Remove-Item $file }
        & "$env:WINDIR\System32\tar.exe" -a -c -f $file -C (Split-Path $out) (Split-Path $out -Leaf)
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Write-Host "Fertig: $file"
    }
    exit 0
}

if ($Probe) {
    $dir = if ($ProbeDir) { $ProbeDir } else { Join-Path $root ("_shots\probe-" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
    # Fenster ohne Fokus schon beim Öffnen (das Spiel setzt es zwar auch selbst, aber erst nach dem ersten Bild);
    # override.cfg gilt nur für diesen Lauf und wird danach wieder gelöscht
    $override = Join-Path $root 'override.cfg'
    Set-Content -Path $override -Encoding ascii -Value "[display]`r`nwindow/size/no_focus=true`r`n"
    Add-Type -AssemblyName System.Windows.Forms
    $other = [System.Windows.Forms.Screen]::AllScreens | Where-Object { -not $_.Primary } | Select-Object -First 1
    $steps = @()
    if ($Only) { $steps += "--only=$Only" }
    $place = if ($other) { @('--position', "$($other.Bounds.X + 40),$($other.Bounds.Y + 60)") } else { @() }
    try {
        & $godotConsole --path $root --audio-driver Dummy @place -- "--probe=$dir" @steps
        $code = $LASTEXITCODE
    }
    finally {
        Remove-Item $override -ErrorAction SilentlyContinue
    }
    exit $code
}

& $godot --path $root
