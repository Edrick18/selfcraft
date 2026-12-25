# Volle Testsuite, je Testklasse ein eigener Prozess: deutlich schneller als nacheinander.
# Vorher bauen: dotnet build tests/Selfcraft.Tests/Selfcraft.Tests.csproj
# Aufruf:       powershell -NoProfile -File tests/suite-parallel.ps1 [-Parallel 5] [-Only Muster]
# Klassen, die Zeiten messen, laufen danach einzeln: Neben den anderen wären ihre Ergebnisse unzuverlässig.
param([int]$Parallel = 5, [string]$Only = "")

$root = Split-Path $PSScriptRoot -Parent
$dll = Join-Path $root "tests\Selfcraft.Tests\bin\Debug\net10.0\Selfcraft.Tests.dll"
if (-not (Test-Path $dll)) { Write-Host "Testprojekt ist nicht gebaut: $dll"; exit 2 }
$alone = @("MesherSpeedTests", "SurvivalTests")
$last = Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter "selfcraft-suite-*" | Sort-Object Name -Descending |
    Where-Object { @(Get-ChildItem $_.FullName -Filter *.txt).Count -gt 50 } | Select-Object -First 1
$dir = Join-Path ([IO.Path]::GetTempPath()) ("selfcraft-suite-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
New-Item -ItemType Directory $dir | Out-Null

# längste zuerst, damit keine am Ende allein läuft: nach den Zeiten des letzten vollen Durchgangs, neue Klassen ganz vorn, ohne Durchgang nach Dateigröße
$classes = Get-ChildItem (Join-Path $PSScriptRoot "Selfcraft.Tests\*.cs") | Sort-Object Length -Descending |
    Select-String -Pattern 'static (?:partial )?class (\w+Tests)\b' | ForEach-Object { $_.Matches[0].Groups[1].Value } |
    Select-Object -Unique | Where-Object { $_ -match $Only }
if ($last) {
    $took = @{}
    foreach ($f in Get-ChildItem $last.FullName -Filter *.txt) {
        $sum = 0
        foreach ($m in [regex]::Matches([IO.File]::ReadAllText($f.FullName), "ok\s+$($f.BaseName)\.\S+ \((\d+) ms\)")) { $sum += [int]$m.Groups[1].Value }
        $took[$f.BaseName] = $sum
    }
    $classes = @($classes | Sort-Object { if ($took.ContainsKey($_)) { $took[$_] } else { [int]::MaxValue } } -Descending)
}

$queue = New-Object System.Collections.Queue
foreach ($c in $classes) { if ($c -notin $alone) { $queue.Enqueue($c) } }
$single = New-Object System.Collections.Queue
foreach ($c in $classes) { if ($c -in $alone) { $single.Enqueue($c) } }
$start = Get-Date
$running = @()
while ($queue.Count -gt 0 -or $single.Count -gt 0 -or $running.Count -gt 0) {
    if ($queue.Count -eq 0 -and $running.Count -eq 0) { $queue.Enqueue($single.Dequeue()) }
    while ($queue.Count -gt 0 -and $running.Count -lt $Parallel) {
        $c = $queue.Dequeue()
        $running += Start-Process dotnet -ArgumentList "`"$dll`"", "$c." -WorkingDirectory $root -RedirectStandardOutput "$dir\$c.txt" -RedirectStandardError "$dir\$c.err" -WindowStyle Hidden -PassThru
    }
    Start-Sleep -Milliseconds 500
    $running = @($running | Where-Object { -not $_.HasExited })
}

$lines = Get-Content "$dir\*.txt" -Encoding UTF8
$ok = @($lines | Where-Object { $_ -match '^  ok\s+(\S+)' } | ForEach-Object { ($_ -split '\s+')[2] } | Sort-Object -Unique).Count
$failed = @($lines | Where-Object { $_ -match 'FEHLER' })
# eine Klasse ohne Schlusszeile ist abgestürzt
$broken = @(Get-ChildItem "$dir\*.txt" | Where-Object { -not (Select-String -Path $_.FullName -Pattern 'Alle \d+ Tests bestanden' -Quiet) } | ForEach-Object BaseName)
$failed | ForEach-Object { Write-Host $_ }
Write-Host ("{0} Tests in {1} Klassen bestanden, {2:0} s. Ausgaben: {3}" -f $ok, @($classes).Count, ((Get-Date) - $start).TotalSeconds, $dir)
if ($broken.Count -gt 0) { Write-Host "Nicht bestanden: $($broken -join ', ')"; exit 1 }
exit 0
