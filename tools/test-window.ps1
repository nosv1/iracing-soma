# The tests in a terminal of their own, started minimized (his, 01-01: "pop up a terminal in the background ... start it
# closed. That way I can open it if I want to see it"). A progress bar and the window's title count the tests as they pass;
# everything also goes to logs/tests/<stamp>.log, whose last line is "SOMA-TESTS-DONE exit=<code>" for Claude to wait on.
#
#   powershell -File tools/test-window.ps1 [-Fast]      starts the window and returns the log's path
#
# -Fast: the fast tier (no Golden, no Slow). The build runs first (Release, no build servers left behind).

param([switch]$Fast, [switch]$InWindow, [string]$Log = "")

# Continue, not Stop: in Windows PowerShell 5.1 a native stderr line through 2>&1 is an error record, and Stop would end the run.
$ErrorActionPreference = "Continue"
$repo = Split-Path -Parent $PSScriptRoot
$totalFile = Join-Path $repo "logs/tests/last-total-$(if ($Fast) { 'fast' } else { 'full' }).txt"

if (-not $InWindow) {
    $dir = Join-Path $repo "logs/tests"
    New-Item -ItemType Directory -Force $dir | Out-Null
    $Log = Join-Path $dir ("{0}{1}.log" -f (Get-Date -Format "yyyyMMdd-HHmmss"), $(if ($Fast) { "-fast" } else { "" }))
    $argList = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $PSCommandPath, "-InWindow", "-Log", "`"$Log`"")
    if ($Fast) { $argList += "-Fast" }
    Start-Process powershell -WindowStyle Minimized -ArgumentList $argList | Out-Null
    Write-Output $Log
    exit 0
}

# In the window from here on.
$tier = if ($Fast) { "fast" } else { "full" }
$Host.UI.RawUI.WindowTitle = "Soma tests ($tier): building"
$total = if (Test-Path $totalFile) { [int](Get-Content $totalFile -TotalCount 1) } else { 0 }
$passed = 0; $failed = 0; $skipped = 0; $code = 1
try {
    Set-Location $repo
    # UTF-8 throughout (Tee-Object writes UTF-16 in Windows PowerShell 5.1, and grep can't find the done line in that).
    Set-Content -Path $Log -Value "build, then the $tier tests, $(Get-Date -Format 'HH:mm:ss')" -Encoding UTF8
    dotnet build Soma.slnx -c Release --disable-build-servers -v q 2>&1 | ForEach-Object { Write-Host "$_"; Add-Content -Path $Log -Value "$_" -Encoding UTF8 }
    if ($LASTEXITCODE -ne 0) { throw "the build failed" }
    $filter = if ($Fast) { @("--filter", "Category!=Golden&Category!=Slow") } else { @() }
    dotnet test Soma.slnx -c Release --no-build --disable-build-servers --logger "console;verbosity=normal" @filter 2>&1 | ForEach-Object {
        $line = "$_"
        Add-Content -Path $Log -Value $line -Encoding UTF8
        if ($line -match '^\s+Passed ') { $passed++ }
        elseif ($line -match '^\s+Failed ') { $failed++; Write-Host $line -ForegroundColor Red }
        elseif ($line -match '^\s+Skipped ') { $skipped++ }
        elseif ($line -notmatch '^\s*$') { Write-Host $line }
        $done = $passed + $failed + $skipped
        if ($done % 25 -eq 0 -or $failed -gt 0) {
            $of = if ($total -gt 0) { " of $total" } else { "" }
            $Host.UI.RawUI.WindowTitle = "Soma tests ($tier): $done$of, $failed failed"
            $pct = if ($total -gt 0) { [Math]::Min(100, [int](100 * $done / $total)) } else { 0 }
            Write-Progress -Activity "Soma tests ($tier)" -Status "$done$of done, $failed failed" -PercentComplete $pct
        }
    }
    $code = $LASTEXITCODE
    Write-Progress -Activity "Soma tests ($tier)" -Completed
    if ($passed + $failed + $skipped -gt 0) { Set-Content -Path $totalFile -Value ($passed + $failed + $skipped) }
} catch {
    Write-Host $_ -ForegroundColor Red
    Add-Content -Path $Log -Value "$_" -Encoding UTF8
} finally {
    $verdict = if ($code -eq 0) { "passed" } else { "FAILED" }
    $Host.UI.RawUI.WindowTitle = "Soma tests ($tier): $verdict, $passed passed, $failed failed"
    Add-Content -Path $Log -Value "SOMA-TESTS-DONE exit=$code passed=$passed failed=$failed skipped=$skipped" -Encoding UTF8
    Write-Host ""
    Write-Host "Soma tests ($tier) $verdict`: $passed passed, $failed failed, $skipped skipped. Log: $Log" -ForegroundColor $(if ($code -eq 0) { "Green" } else { "Red" })
    Read-Host "Enter closes this window" | Out-Null
}
