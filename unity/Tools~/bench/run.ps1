# Runs the Node and .NET benchmarks (same workloads) and writes a markdown table: unity/Tools~/bench/run.ps1
# Output: the table on screen and in unity/Tools~/bench/results.md (not committed: machine-specific; paste it in PARITY.md's evidence column).
$ErrorActionPreference = 'Stop'
$env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$unity = Split-Path -Parent (Split-Path -Parent $here)

$node = (& node --expose-gc (Join-Path $here 'bench.mjs')) | Select-Object -Last 1 | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw 'node bench failed' }
$net = (& dotnet run -c Release --project (Join-Path $unity 'bench')) | Select-Object -Last 1 | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw 'dotnet bench failed' }

$rows = @('| Workload | Node (ms) | .NET (ms) | Node / .NET | Checksums |', '|---|---:|---:|---:|---|')
foreach ($n in $node.results) {
    $d = $net.results | Where-Object { $_.workload -eq $n.workload }
    $same = if ($n.checksum -eq $d.checksum) { 'equal' } else { "DIFFER: $($n.checksum) vs $($d.checksum)" }
    $rows += '| {0} | {1} | {2} | {3:N1}x | {4} |' -f $n.workload, $n.medianMs, $d.medianMs, ($n.medianMs / $d.medianMs), $same
}
$rows | Set-Content -Encoding utf8 (Join-Path $here 'results.md')
$rows
