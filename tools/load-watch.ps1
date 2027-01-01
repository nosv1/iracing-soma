# How the PC is loaded while he races (his ask, 2027-01-01): every process's CPU, each logical processor, iRacing's
# busiest threads, the GPU and its memory, every 5 s from iRacing's start to its close. One CSV per run in logs/load/.
# Read it with tools/load-report.py. Runs at idle priority so it never takes time from the sim.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\load-watch.ps1            (waits up to 24 h for iRacing)
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\load-watch.ps1 -WaitHours 0   (iRacing must be running)
param(
    [ValidateRange(0, 48)][double]$WaitHours = 24,
    [ValidateRange(1, 60)][int]$IntervalS = 5,
    [ValidateRange(0.001, 24)][double]$MaxHours = 12,
    [string]$SimName = 'iRacingSim64DX11' # another process's name only to try the script out
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Rule 3: rows kept per sample. A process under this share of one core isn't written.
$MinProcPercent = 0.5
$MaxThreadsKept = 12
$MaxThreadsLooked = 2048

function Wait-Sim([double]$hours) {
    $deadline = (Get-Date).AddHours($hours)
    for ($i = 0; $i -lt 100000; $i++) {
        $sim = Get-Process -Name $SimName -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $sim) { return $sim }
        if ((Get-Date) -ge $deadline) { return $null }
        Start-Sleep -Seconds 10
    }
    return $null
}

function Get-ThreadTimes($proc) {
    $times = @{}
    $proc.Refresh()
    foreach ($t in ($proc.Threads | Select-Object -First $MaxThreadsLooked)) {
        try { $times[$t.Id] = $t.TotalProcessorTime.TotalMilliseconds }
        catch [System.InvalidOperationException] { continue } # the thread ended while read
    }
    return $times
}

function Write-Threads($out, [string]$stamp, $before, $after, [double]$elapsedMs) {
    $busy = foreach ($id in $after.Keys) {
        if ($before.ContainsKey($id)) {
            [pscustomobject]@{ Id = $id; Pct = 100.0 * ($after[$id] - $before[$id]) / $elapsedMs }
        }
    }
    foreach ($t in ($busy | Sort-Object Pct -Descending | Select-Object -First $MaxThreadsKept)) {
        $out.WriteLine(('{0},thread,{1},{2:F1}' -f $stamp, $t.Id, $t.Pct))
    }
}

function Write-Counters($out, [string]$stamp, $samples, $names) {
    foreach ($s in $samples) {
        $path = $s.Path
        $v = $s.CookedValue
        if ($path -match '\\process\((.+?)(#\d+)?\)\\% processor time$') {
            $n = $Matches[1]
            if ($n -ne '_total' -and $n -ne 'idle' -and $v -ge $MinProcPercent) { $out.WriteLine(('{0},proc,{1},{2:F1}' -f $stamp, $n, $v)) }
        } elseif ($path -match '\\processor\((\d+)\)\\% processor time$') {
            $out.WriteLine(('{0},core,{1},{2:F1}' -f $stamp, $Matches[1], $v))
        } elseif ($path -match 'pid_(\d+)_.*engtype_3d\)\\utilization percentage$') {
            if ($v -ge $MinProcPercent) { $out.WriteLine(('{0},gpu,{1},{2:F1}' -f $stamp, (Get-PidName $names $Matches[1]), $v)) }
        } elseif ($path -match '\\gpu adapter memory\(.+\)\\dedicated usage$') {
            if ($v -gt 0) { $out.WriteLine(('{0},vram,total,{1:F0}' -f $stamp, ($v / 1MB))) }
        }
    }
}

function Get-PidName($names, [string]$id) {
    $key = [int]$id
    if ($names.ContainsKey($key)) { return $names[$key] }
    return "pid$id"
}

function Get-PidNames {
    $names = @{}
    foreach ($p in (Get-Process | Select-Object -First 4096)) { $names[$p.Id] = $p.ProcessName.ToLowerInvariant() }
    return $names
}

function Watch-Sim($sim, [string]$csv) {
    $counters = @('\Process(*)\% Processor Time', '\Processor(*)\% Processor Time',
        '\GPU Engine(*engtype_3D)\Utilization Percentage', '\GPU Adapter Memory(*)\Dedicated Usage')
    $maxSamples = [int](3600 * $MaxHours / $IntervalS)
    $out = [System.IO.StreamWriter]::new($csv, $false, [System.Text.UTF8Encoding]::new($false))
    try {
        $out.WriteLine('time,kind,name,value')
        $names = Get-PidNames
        for ($i = 0; $i -lt $maxSamples -and -not $sim.HasExited; $i++) {
            $before = Get-ThreadTimes $sim
            $clock = [System.Diagnostics.Stopwatch]::StartNew()
            $set = Get-Counter -Counter $counters -SampleInterval $IntervalS -MaxSamples 1 -ErrorAction SilentlyContinue
            if ($sim.HasExited) { break }
            $after = Get-ThreadTimes $sim
            $stamp = (Get-Date).ToString('yyyy-MM-ddTHH:mm:ss')
            if ($i % 60 -eq 0) { $names = Get-PidNames } # new processes' names, every 5 min
            if ($null -ne $set) { Write-Counters $out $stamp $set.CounterSamples $names }
            Write-Threads $out $stamp $before $after $clock.Elapsed.TotalMilliseconds
            $out.Flush()
        }
    } finally {
        $out.Dispose()
    }
}

$me = Get-Process -Id $PID
$me.PriorityClass = [System.Diagnostics.ProcessPriorityClass]::Idle
$folder = Join-Path (Split-Path -Parent $PSScriptRoot) 'logs\load'
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$sim = Wait-Sim $WaitHours
if ($null -eq $sim) {
    Write-Output "iRacing didn't start within $WaitHours h; nothing recorded."
    exit 1
}
$csv = Join-Path $folder ((Get-Date).ToString('yyyyMMdd-HHmmss') + '.csv')
Write-Output "iRacing is running (pid $($sim.Id)); recording to $csv"
Watch-Sim $sim $csv
Write-Output "iRacing closed; $csv written."
