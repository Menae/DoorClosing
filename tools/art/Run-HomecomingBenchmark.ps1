# The benchmark build includes this launcher next to GraduationProject.exe.
# Example: .\Run-HomecomingBenchmark.ps1 -screen-width 1280 -screen-height 720 -vis-quality Medium -vis-output C:\Temp\vis.json
param([switch]$CleanupOnly)
$ErrorActionPreference = 'Stop'

function Clear-BenchmarkData {
    $profilePath = [Environment]::GetFolderPath('UserProfile')
    $companyPath = [IO.Path]::GetFullPath((Join-Path $profilePath 'AppData\LocalLow\DefaultCompany'))
    $target = Join-Path $companyPath 'GraduationProject-VIS-Benchmark'
    if (Test-Path -LiteralPath $target) {
        $resolved = (Resolve-Path -LiteralPath $target).ProviderPath
        if ($resolved -ne $target) { throw "Unexpected benchmark directory: $resolved" }
        # Do not traverse a redirected parent, directory or file.
        for ($item = Get-Item -LiteralPath $target; $item.FullName -ne $profilePath; $item = $item.Parent) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked path: $item" }
        }
        $pending = [Collections.Generic.Stack[string]]::new()
        $pending.Push($resolved)
        while ($pending.Count) {
            foreach ($child in Get-ChildItem -LiteralPath $pending.Pop() -Force) {
                if ($child.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked path: $child" }
                if ($child.PSIsContainer) { $pending.Push($child.FullName) }
            }
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
    $settingsKey = 'HKCU:\Software\DefaultCompany\GraduationProject-VIS-Benchmark'
    if (Test-Path -LiteralPath $settingsKey) { Remove-Item -LiteralPath $settingsKey -Recurse -Force }
}

if ($CleanupOnly) { Clear-BenchmarkData; return }
$build = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot 'build.json') | ConvertFrom-Json
if ($build.status -ne 'Succeeded' -or $build.extraScriptingDefines -notcontains 'VIS_BENCHMARK') {
    throw 'Use the launcher in a completed VIS_BENCHMARK build.'
}
try {
    $player = Join-Path $PSScriptRoot 'GraduationProject.exe'
    # Piping a GUI executable waits for it to exit and release its data files.
    & $player -vis-benchmark @args | Out-Host
    $playerExitCode = $LASTEXITCODE
} finally {
    Clear-BenchmarkData
}
exit $playerExitCode
