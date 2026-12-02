# Keeps a test launch of a Windows player from leaving screen settings in the user's registry.
# A player launch writes values such as "Screenmanager Resolution Width_h..." and "Window Position X/Y".
#   save  : before the launch, record the value names that exist now
#   clean : after the player has quit, remove only the values added since save
#   list  : show the value names now
# Default key: the exhibition build (14 values before any test launch on 2026-12-01).
param([ValidateSet('save', 'clean', 'list')][string]$Mode = 'list',
      [string]$Key = 'HKCU:\Software\DefaultCompany\Homecoming Exhibition',
      [string]$SnapshotPath = (Join-Path $env:TEMP 'homecoming-player-registry.txt'))

$names = if (Test-Path $Key) { @((Get-Item $Key).Property) } else { @() }
switch ($Mode) {
    'list' { $names; "($($names.Count) values in $Key)" }
    'save' {
        $names | Set-Content -Encoding utf8 $SnapshotPath
        "saved $($names.Count) value names of $Key to $SnapshotPath"
    }
    'clean' {
        if (-not (Test-Path $SnapshotPath)) { throw "No snapshot at $SnapshotPath. Run -Mode save before the launch." }
        $before = @(Get-Content -Encoding utf8 $SnapshotPath | ForEach-Object { $_.Trim([char]0xFEFF) })
        $added = @($names | Where-Object { $before -notcontains $_ })
        foreach ($name in $added) { Remove-ItemProperty -Path $Key -Name $name; "removed $name" }
        $left = @((Get-Item $Key).Property).Count
        "removed $($added.Count); $left values left (snapshot had $($before.Count))"
    }
}
