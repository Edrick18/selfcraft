# Selfcraft starten
#   .\start.ps1            Spiel bauen und starten
#   .\start.ps1 -Editor    Godot-Editor öffnen
#   .\start.ps1 -Server    eigenen Server starten (Einstellungen in server-data\serverconfig.json)
#   .\start.ps1 -Tests     automatische Tests
#   .\start.ps1 -Exe       Ordner zum Doppelklicken bauen: build\Selfcraft\Selfcraft.exe (anderer Ort mit -ExeDir).
#                          Er hat eine eigene Kopie von allem, also läuft er weiter, während hier gebaut wird, und auch auf
#                          Rechnern ohne Godot und .NET. Mit -Zip entsteht daneben Selfcraft-Windows.zip zum Weitergeben.
#   .\start.ps1 -Exe -Release
#                          Derselbe Ordner als echtes Godot-Release (export_presets.cfg): Selfcraft.exe ist die Export-Vorlage statt des
#                          Editors. Die Vorlage windows_release_x86_64.exe (4.7.stable.mono) gehört nach build\vorlagen\, oder
#                          SELFCRAFT_VORLAGE nennt ihren Ort.
#                          In beiden Fassungen liegt im Ordner Server der eigene Server zum Doppelklicken (start\server).
#   .\start.ps1 -Probe     Probelauf mit Fenster (Fotos und Ergebnis in _shots\probe-<Zeit> oder -ProbeDir)
#                          -Only Schritt1,Schritt2 lässt nur diese Schritte laufen.
#                          Das Fenster öffnet sich auf dem zweiten Bildschirm, ohne Fokus, ohne Ton und ohne die Maus einzufangen.
param(
    [switch]$Editor,
    [switch]$Server,
    [switch]$Tests,
    [switch]$Exe,
    [string]$ExeDir,
    [switch]$Release,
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

function Write-Zip([string]$folder) {
    $file = Join-Path (Split-Path $folder) 'Selfcraft-Windows.zip'
    if (Test-Path $file) { Remove-Item $file }
    # Wer den Server aus diesem Ordner startet, hat dort seine Welt und sein Passwort: nie mit weitergeben
    & "$env:WINDIR\System32\tar.exe" -a -c -f $file --exclude "$(Split-Path $folder -Leaf)/Server/Daten" -C (Split-Path $folder) (Split-Path $folder -Leaf)
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "Fertig: $file"
}

# Der eigene Server (src\Selfcraft.Server) kommt ins Paket, ohne .NET doppelt mitzuliefern: in der Release-Fassung liegt er neben dem .NET
# des Spiels, sonst nimmt er das aus laufzeit\dotnet. Startdatei und Anleitung stehen im Ordner Server; Server\Daten bleibt unberuehrt.
function Add-Server([string]$out, [string]$place, [switch]$WithRuntime) {
    $made = Join-Path $root 'src\Selfcraft.Server\bin\paket'
    if (Test-Path $made) { Remove-Item $made -Recurse -Force }
    # Die Schalter wie beim Export von Godot (ohne Debug-Symbole), damit Selfcraft.Core.dll dieselbe ist
    dotnet publish "$root\src\Selfcraft.Server\Selfcraft.Server.csproj" -c ExportRelease -r win-x64 --self-contained $(if ($WithRuntime) { 'true' } else { 'false' }) `
        -p:DebugType=None -p:DebugSymbols=false -p:NuGetAudit=false -o $made -nologo -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    New-Item -ItemType Directory -Force $place, "$out\Server" | Out-Null
    foreach ($file in 'SelfcraftServer.exe', 'SelfcraftServer.dll', 'SelfcraftServer.deps.json', 'SelfcraftServer.runtimeconfig.json') { Copy-Item "$made\$file" "$place\$file" -Force }
    $core = Join-Path $place 'Selfcraft.Core.dll'
    if (-not $WithRuntime) { Copy-Item "$made\Selfcraft.Core.dll" $core -Force }
    elseif ((Get-FileHash $core).Hash -ne (Get-FileHash "$made\Selfcraft.Core.dll").Hash) {
        Write-Host 'Selfcraft.Core.dll von Spiel und Server ist verschieden.' -ForegroundColor Red
        exit 1
    }
    Copy-Item "$root\start\server\*" "$out\Server" -Force
}

if ($Exe) {
    $out = if ($ExeDir) { $ExeDir } else { Join-Path $root 'build\Selfcraft' }
    $out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($out)
    $engine = Join-Path $out 'laufzeit\Selfcraft-Spiel.exe'
    if (Get-Process 'Selfcraft-Spiel', 'Selfcraft' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $engine -or $_.Path -eq "$out\Selfcraft.exe" }) {
        Write-Host 'Das Spiel aus diesem Ordner ist noch offen. Bitte erst beenden, dann noch einmal.' -ForegroundColor Red
        exit 1
    }
    if (Get-Process 'SelfcraftServer' -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith("$out\", 'OrdinalIgnoreCase') }) {
        Write-Host 'Der Server aus diesem Ordner laeuft noch. Bitte erst beenden (stop), dann noch einmal.' -ForegroundColor Red
        exit 1
    }
}

if ($Exe -and $Release) {
    $data = Join-Path $out 'data_Selfcraft_windows_x86_64'
    $net = Join-Path $env:ProgramFiles 'dotnet'
    $template = Join-Path $root 'build\vorlagen\windows_release_x86_64.exe'
    New-Item -ItemType Directory -Force (Split-Path $template) | Out-Null
    Set-Content -Path (Join-Path (Split-Path $template) '.gdignore') -Value '' -Encoding ascii
    if ($env:SELFCRAFT_VORLAGE) { Copy-Item $env:SELFCRAFT_VORLAGE $template -Force }
    if (-not (Test-Path $template)) {
        Write-Host "Export-Vorlage fehlt: $template (aus den .NET-Vorlagen 4.7.stable.mono), oder SELFCRAFT_VORLAGE setzen." -ForegroundColor Red
        exit 1
    }
    # Reste einer Fassung mit Editor oder eines fruehen Exports, sonst kommen sie mit ins ZIP
    foreach ($old in 'spiel', 'laufzeit', 'data_Selfcraft_windows_x86_64', 'Selfcraft.pck', 'Selfcraft.exe') {
        $place = Join-Path $out $old
        if (Test-Path $place) { Remove-Item $place -Recurse -Force }
    }
    New-Item -ItemType Directory -Force $out | Out-Null
    # Von Grund auf bauen: sonst uebernimmt der Export Zwischenstaende eines frueheren Baus mit anderen Schaltern
    foreach ($project in @("$root\.godot\mono\temp") + @(Get-ChildItem "$root\src" -Directory | ForEach-Object { $_.FullName })) {
        foreach ($place in "$project\obj\ExportRelease", "$project\bin\ExportRelease") {
            if (Test-Path $place) { Remove-Item $place -Recurse -Force }
        }
    }
    & $godotConsole --headless --path $root --import
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    & $godotConsole --headless --path $root --export-release Windows "$out\Selfcraft.exe"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$out\Selfcraft.pck") -or -not (Test-Path "$data\Selfcraft.dll")) {
        Write-Host 'Der Export ging nicht.' -ForegroundColor Red
        exit 1
    }
    # .NET kommt aus dem NuGet-Cache. Ist dort eine Datei beschaedigt (Platte), passt Microsofts Unterschrift nicht mehr.
    $bad = Get-ChildItem "$data\*" -Include *.dll, *.exe | Where-Object { $_.Name -notlike 'Selfcraft*' -and $_.Name -ne 'GodotSharp.dll' -and (Get-AuthenticodeSignature $_.FullName).Status -ne 'Valid' }
    if ($bad) {
        Write-Host "Beschaedigte .NET-Dateien: $($bad.Name -join ', ')" -ForegroundColor Red
        Write-Host "Den Ordner microsoft.netcore.app.runtime.win-x64 unter $env:USERPROFILE\.nuget\packages loeschen und noch einmal bauen." -ForegroundColor Red
        Remove-Item "$out\Selfcraft.exe", "$out\Selfcraft.pck", $data -Recurse -Force
        exit 1
    }
    foreach ($file in 'LICENSE.txt', 'ThirdPartyNotices.txt') { Copy-Item "$net\$file" "$data\$file" -Force }
    Add-Server $out $data -WithRuntime
    # Die Texte fuer Spieler nennen die Ordner der Fassung mit Editor
    foreach ($text in @(
            @('Lies mich.txt', 'die Ordner "laufzeit" und "spiel"', 'die Datei "Selfcraft.pck" und den Ordner "data_Selfcraft_windows_x86_64"'),
            @('Read me.txt', 'the folders "laufzeit" and "spiel"', 'the file "Selfcraft.pck" and the folder "data_Selfcraft_windows_x86_64"'),
            @('Lizenzen.txt', 'laufzeit\dotnet', 'data_Selfcraft_windows_x86_64'))) {
        $content = [IO.File]::ReadAllText("$root\start\$($text[0])")
        if (-not $content.Contains($text[1])) { Write-Host "In $($text[0]) fehlt die Stelle zum Anpassen." -ForegroundColor Red; exit 1 }
        [IO.File]::WriteAllText("$out\$($text[0])", $content.Replace($text[1], $text[2]), [Text.UTF8Encoding]::new($true))
    }
    Set-Content -Path (Join-Path $out '.gdignore') -Value '' -Encoding ascii
    Write-Host "Fertig: $out\Selfcraft.exe"
    if ($Zip) { Write-Zip $out }
    exit 0
}

if ($Exe) {
    foreach ($old in 'data_Selfcraft_windows_x86_64', 'Selfcraft.pck') {
        $place = Join-Path $out $old
        if (Test-Path $place) { Remove-Item $place -Recurse -Force }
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
    Add-Server $out "$out\laufzeit\server"
    Copy-Item "$root\start\Lies mich.txt", "$root\start\Read me.txt", "$root\start\Lizenzen.txt" $out -Force
    if (-not (Test-Path $engine) -or (Get-Item $engine).Length -ne (Get-Item $godot).Length) { Copy-Item $godot $engine -Force }
    # Der Editor von Godot soll die Kopie im Projektordner nicht mit einlesen
    Set-Content -Path (Join-Path $out '.gdignore') -Value '' -Encoding ascii
    # Der C#-Übersetzer, den Windows mitbringt: So entsteht eine einzelne kleine Datei mit Symbol
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /target:winexe /optimize+ /codepage:65001 "/win32icon:$root\icon.ico" /reference:System.Windows.Forms.dll "/out:$out\Selfcraft.exe" "$root\start\Starter.cs"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "Fertig: $out\Selfcraft.exe"
    if ($Zip) { Write-Zip $out }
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
