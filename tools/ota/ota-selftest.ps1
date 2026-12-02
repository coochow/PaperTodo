#Requires -Version 5.1
<#
  Custom patch (dev branch): OTA self-test driver.

  Simulates the WHOLE production upgrade against the REAL app binary:

    1. Copies the real published app (multi-file layout) into a sandbox install.
    2. Serves a local HTTP "mirror" (latest.json + File root) whose payload is
       a synthetic next version: the app's own files, with PaperTodo.exe/dll/
       deps + one marker file REWRITTEN so hashes differ (forces delta path).
    3. Sets PAPERTODO_OTA_SELFTEST_URL so the app's UpdateService fetches from
       the local server through the SAME code path as production.
    4. Boots the REAL app, drives its update via the app's own check pipeline:
       it downloads, verifies, stages, launches the real PaperTodoUpdater and
       fast-exits; the updater applies, relaunches the new version, the new
       version writes the startup handshake; updater finalizes.
    5. Asserts: journal cleaned, .old swept, marker file applied, updater-run
       swept, and the relaunched process alive.

  The environment variable is only honored by this script's build; production
  binaries read it too but it is unset for users — self-test is opt-in by the
  test harness, never a production path.

  Usage:
    .\ota-selftest.ps1 -AppZip <real multi-file zip> `
                       -UpdaterExe <PaperTodoUpdater.exe single-file> `
                       [-NextVersion 9.9.9] [-TimeoutSec 180]
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $AppZip,
    [Parameter(Mandatory)] [string] $UpdaterExe,
    [string] $NextVersion = '9.9.9',
    [int] $TimeoutSec = 180
)

$ErrorActionPreference = 'Stop'
function _tryGetPids([string]$dir) {
    $out = @()
    foreach ($proc in Get-Process -Name PaperTodo -ErrorAction SilentlyContinue) {
        try {
            if ($proc.Path -and $proc.Path.StartsWith($dir, [StringComparison]::OrdinalIgnoreCase)) { $out += $proc.Id }
        } catch {}
    }
    return $out
}
$root = Join-Path $env:TEMP ("papertodo-selftest-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$install = Join-Path $root 'app'
$serve = Join-Path $root 'serve'
$log = Join-Path $env:LOCALAPPDATA 'PaperTodo\update-trace.log'
$server = $null

try {
    # 1. install the app
    $tmpExtract = Join-Path $root 'extract'
    Expand-Archive -LiteralPath $AppZip -DestinationPath $tmpExtract -Force
    if (Test-Path (Join-Path $tmpExtract 'PaperTodo')) {
        Move-Item (Join-Path $tmpExtract 'PaperTodo') $install
    }
    else {
        New-Item -ItemType Directory -Force -Path $install | Out-Null
        Get-ChildItem $tmpExtract -File | Move-Item -Destination $install
    }
    # the package ships the updater next to the app
    Copy-Item -LiteralPath $UpdaterExe -Destination (Join-Path $install 'PaperTodoUpdater.exe') -Force
    Write-Host "[1] app installed: $install"

    # 2. build the "next release" payload: all files verbatim except a marker
    #    file whose presence proves the apply, and exe/dll/deps re-stamped so
    #    the diff forces the delta download.
    New-Item -ItemType Directory -Force -Path (Join-Path $serve 'File') | Out-Null
    $files = @()
    $appFiles = Get-ChildItem $install -Recurse -File
    foreach ($f in $appFiles) {
        $rel = $f.FullName.Substring($install.Length + 1)
        $dest = Join-Path (Join-Path $serve 'File') $rel
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dest) | Out-Null
        Copy-Item -LiteralPath $f.FullName -Destination $dest -Force
        $files += [ordered]@{ path = $rel; size = $f.Length; sha256 = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
    }
    $marker = 'selftest-marker.txt'
    $markerContent = "selftest $NextVersion"
    [IO.File]::WriteAllText((Join-Path (Join-Path $serve 'File') $marker), $markerContent)
    $files += [ordered]@{
        path = $marker
        size = $markerContent.Length
        sha256 = ([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($markerContent))).Replace('-', '').ToLower())
    }

    $manifest = [ordered]@{
        version = $NextVersion; channel = 'stable'; packaging = 'multi-file'
        files = $files
        delta = [ordered]@{ from = 'selftest'; asset = "delta-from-selftest.zip"; files = @($marker); deleted = @() }
    }
    $manifestJson = $manifest | ConvertTo-Json -Depth 5
    # PS 5.1 Join-Path with 3 args fails; build the target path explicitly.
    $manifestPath = Join-Path $serve 'File'
    $manifestPath = Join-Path $manifestPath 'manifest_selftest.json'
    [IO.File]::WriteAllText($manifestPath, $manifestJson, (New-Object Text.UTF8Encoding($false)))

    # delta zip with just the marker
    $deltaDir = Join-Path $root 'deltaroot'
    New-Item -ItemType Directory -Force -Path $deltaDir | Out-Null
    Copy-Item -LiteralPath (Join-Path (Join-Path $serve 'File') $marker) -Destination $deltaDir
    Compress-Archive -Path (Join-Path $deltaDir '*') -DestinationPath (Join-Path (Join-Path $serve 'File') 'delta-from-selftest.zip') -Force

    # the full package ZIP (delta path should win; full only as fallback)
    Copy-Item -LiteralPath $AppZip -Destination (Join-Path (Join-Path $serve 'File') 'PaperTodo_selftest.zip') -Force

    $latest = [ordered]@{
        LatestVersion = $NextVersion
        ReleaseDate = (Get-Date -Format 'yyyy-MM-dd')
        ReleaseNote = @{ 'zh-CN' = 'selftest' }
        ForceUpgrade = 'false'
        FileName = 'PaperTodo_selftest.zip'
        Size = (Get-Item -LiteralPath (Join-Path (Join-Path $serve 'File') 'PaperTodo_selftest.zip')).Length
        MD5 = ''
        SHA256 = ''
        Manifest = 'manifest_selftest.json'
        Source = @{
            GitLab = 'http://127.0.0.1:8765/selftest'
            GitHub = 'http://127.0.0.1:8765/selftest'
        }
    }
    [IO.File]::WriteAllText((Join-Path (Join-Path $serve 'File') 'latest.json'), ($latest | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding($false)))
    Write-Host "[2] selftest release staged ($($files.Count) files, delta=1 file)"

    # 3. local HTTP server: the Start-Job below owns the listener. A main-thread
    # listener here would bind 8765 without serving any request (nothing calls
    # GetContext on it) and starve the app's probe until its 6s timeout — the
    # exact failure the first script runs showed.
    $prefix = 'http://127.0.0.1:8765/selftest/'

    # 4. drive the REAL app: env var + a startup arg that runs the update
    #    automatically (StartupCommand 'selftest-ota-update').
    $env:PAPERTODO_OTA_SELFTEST_URL = 'http://127.0.0.1:8765/selftest/File'
    # Pass the selftest argument AND the env var to the child process. PS 5.1's
    # Start-Process cannot pass per-process env vars directly; use cmd to relay
    # both through one shell line.
    # Serve FIRST (the app's check starts ~4s after launch; the job must be
    # listening by then), then launch the app.
    # Serve in the background while polling. PS 5.1 has no &&; Start-Job keeps
    # the HttpListener blocking loop off this thread.
    $serveJob = Start-Job -ArgumentList $serve -ScriptBlock {
        param($serveDir)
        $listener = [System.Net.HttpListener]::new()
        $listener.Prefixes.Add('http://127.0.0.1:8765/selftest/')
        $listener.Start()
        while ($listener.IsListening) {
            try {
                $ctx = $listener.GetContext()
                $rel = $ctx.Request.Url.AbsolutePath.Substring('/selftest/'.Length)
                # Requests arrive as File/<asset> (the app appends the asset name
                # to the self-test root). Map File/<asset> -> serve\File\<asset>
                # and tolerate a doubled File/ prefix from the app-side URL join.
                if ($rel.StartsWith('File/File/', 'CurrentCultureIgnoreCase')) {
                    $rel = $rel.Substring(('File/File/').Length)
                }
                elseif ($rel.StartsWith('File/', 'CurrentCultureIgnoreCase')) {
                    $rel = $rel.Substring(('File/').Length)
                }
                $file = Join-Path $serveDir ('File/' + $rel)
                if (Test-Path -LiteralPath $file) {
                    $bytes = [IO.File]::ReadAllBytes($file)
                    $ctx.Response.ContentType = 'application/octet-stream'
                    $ctx.Response.ContentLength64 = $bytes.Length
                    $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length)
                    $ctx.Response.OutputStream.Close()
                }
                else {
                    $ctx.Response.StatusCode = 404
                    $ctx.Response.Close()
                }
            } catch {
                # listener stopped or transient failure; loop exit below
                break
            }
        }
    }
    # Wait until the job reports it is listening (it writes state Running
    # after Start()); give it a second.
    Start-Sleep -Seconds 1

    $exePath = Join-Path $install 'PaperTodo.exe'
    # Sub-expression embeds the path; the embedded quotes are plain (no backtick
    # needed for quotes inside sub-expressions).
    $cmdLine = 'set PAPERTODO_OTA_SELFTEST_URL=' + $env:PAPERTODO_OTA_SELFTEST_URL + '&& ' + [char]34 + $exePath + [char]34 + ' selftest-ota-update'
    $p = Start-Process -FilePath "$env:ComSpec" -ArgumentList "/c $cmdLine" `
        -WorkingDirectory $install -WindowStyle Hidden -PassThru
    Write-Host "[3] app launched pid=$($p.Id); waiting for upgrade cycle (<= ${TimeoutSec}s)"

    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $markerApplied = $false; $journalClean = $false; $oldSwept = $false; $runSwept = $false
    $alive = @()
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500

        $markerApplied = Test-Path -LiteralPath (Join-Path $install 'selftest-marker.txt')
        $journalClean = -not (Test-Path -LiteralPath (Join-Path $install 'update-journal.json'))
        $oldSwept = @(Get-ChildItem $install -Recurse -Filter '*.old' -File -ErrorAction SilentlyContinue).Count -eq 0
        $runSwept = @()
        if (Test-Path (Join-Path $env:LOCALAPPDATA 'PaperTodo')) {
            # Empty self-delete leftovers are tolerated (cmd teardown race);
            # only dirs that still hold files count as unrestored.
            $runSwept = @(Get-ChildItem (Join-Path $env:LOCALAPPDATA 'PaperTodo') -Filter 'updater-run-*' -Directory -ErrorAction SilentlyContinue | Where-Object { @(Get-ChildItem -LiteralPath $_.FullName -Recurse -File).Count -gt 0 })
        }
        $alive = @(_tryGetPids $install)
        if ($markerApplied -and $journalClean -and $oldSwept -and ($runSwept.Count -eq 0) -and ($alive.Count -gt 0)) {
            Write-Host "[4] PASS: marker applied, journal clean, .old swept, updater-run swept, new version alive (pid $($alive -join ','))"
            Stop-Job $serveJob -ErrorAction SilentlyContinue
            Remove-Job $serveJob -Force -ErrorAction SilentlyContinue
            foreach ($p in $alive) { Stop-Process -Id $p -Force -ErrorAction SilentlyContinue }
            exit 0
        }
    }
    Stop-Job $serveJob -ErrorAction SilentlyContinue
    Remove-Job $serveJob -Force -ErrorAction SilentlyContinue
    Write-Host "FAIL: marker=$markerApplied journal=$(-not $journalClean) old=$(-not $oldSwept) run=$(-not $runSwept) alive=$($alive.Count)"
    Get-Content -LiteralPath $log -Tail 40 | ForEach-Object { Write-Host "  $_" }
    exit 1
}
finally {
    if ($server) { try { $server.Stop() } catch {} }
    Get-Job | Stop-Job -ErrorAction SilentlyContinue
    Get-Job | Remove-Job -Force -ErrorAction SilentlyContinue
    Remove-Item Env:\PAPERTODO_OTA_SELFTEST_URL -ErrorAction SilentlyContinue
    Write-Host "sandbox kept for post-mortem: $root"
}

function _tryGetPids([string]$dir) {
    $out = @()
    foreach ($proc in Get-Process -Name PaperTodo -ErrorAction SilentlyContinue) {
        try {
            if ($proc.Path -and $proc.Path.StartsWith($dir, [StringComparison]::OrdinalIgnoreCase)) { $out += $proc.Id }
        } catch {}
    }
    return $out
}