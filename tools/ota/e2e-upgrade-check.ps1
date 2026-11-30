#Requires -Version 5.1
<#
  Custom patch (dev branch): OTA end-to-end release gate.

  Simulates a REAL upgrade against the independent updater:

    1. Extract the PREVIOUS official release ZIP into a sandbox install dir
       (the "old client" — must be the real published artifact, not a local
       build, so its updater code/manifest layout is what users actually run).
    2. Drop the NEW release's payload into staging as the host would:
       manifest + journal-input.json + apply/ files (delta set).
    3. Copy PaperTodoUpdater.exe, invoke it with the sandbox appDir and a fake
       host PID (0 = no waiting), and let it do the journal transaction.
    4. Assert: updater exit code 0, PaperTodo.exe replaced, hashes match the
       new manifest, no .old left, journal gone, handshake written.

  Usage:
    .\e2e-upgrade-check.ps1 -PreviousZip <path-to-old-multi-file.zip> `
                             -NewManifest <path-to-new-manifest.json> `
                             -NewApplyRoot <path-to-staged-apply-dir> `
                             -UpdaterExe <path-to-PaperTodoUpdater.exe>

  The handshake is asserted via the journal file before the updater's wait
  times out: in the sandbox the app is never started, so this script fakes
  the handshake by writing "handshake-ok" itself. Rollback paths are covered
  by separate fault-injection scenarios (see fault-matrix.md).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PreviousZip,
    [Parameter(Mandatory)] [string] $NewManifest,
    [Parameter(Mandatory)] [string] $NewApplyRoot,
    [Parameter(Mandatory)] [string] $UpdaterExe
)

$ErrorActionPreference = 'Stop'
$watch = $null

$sandboxRoot = Join-Path $env:TEMP ("papertodo-ota-e2e-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$appDir = Join-Path $sandboxRoot 'app'
$stagingRoot = Join-Path $sandboxRoot 'staging'

try {
    # --- 1. install the previous release ---
    Expand-Archive -LiteralPath $PreviousZip -DestinationPath $sandboxRoot -Force
    if (Test-Path (Join-Path $sandboxRoot 'PaperTodo')) {
        Move-Item (Join-Path $sandboxRoot 'PaperTodo') $appDir
    }
    else {
        # flat layout
        New-Item -ItemType Directory -Force -Path $appDir | Out-Null
        Get-ChildItem $sandboxRoot -File | Move-Item -Destination $appDir
    }
    Write-Host "[1] previous release installed: $appDir"

    # --- 2. build staging as the host app would ---
    $manifest = Get-Content -LiteralPath $NewManifest -Raw | ConvertFrom-Json
    New-Item -ItemType Directory -Force -Path $stagingRoot | Out-Null
    $applyRoot = Join-Path $stagingRoot 'apply'
    New-Item -ItemType Directory -Force -Path $applyRoot | Out-Null

    # PS 5.1's [IO.Path] lacks GetRelativePath; compute from substring instead.
    $appDirFull = (Get-Item -LiteralPath $appDir).FullName.TrimEnd('\') + '\'
    $oldHash = @{}
    Get-ChildItem $appDir -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($appDirFull.Length)
        $oldHash[$rel] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }

    $files = @()
    $changed = 0
    foreach ($f in $manifest.files) {
        $old = $oldHash[$f.path]
        if ($old -eq $f.sha256) { continue }
        $changed++
        $src = Join-Path $NewApplyRoot $f.path
        if (-not (Test-Path -LiteralPath $src)) {
            throw "apply root is missing manifest file: $($f.path)"
        }
        $dst = Join-Path $applyRoot $f.path
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
        Copy-Item -LiteralPath $src -Destination $dst -Force
        $files += [ordered]@{ path = $f.path; sha256 = $f.sha256 }
    }
    $deleted = @($oldHash.Keys | Where-Object {
        $p = $_; -not ($manifest.files | Where-Object { $_.path -eq $p })
    })
    $plan = [ordered]@{
        applyRoot   = $applyRoot
        hostVersion = 'e2e'
        files       = $files
        deleted     = @($deleted | ForEach-Object { $_ })
    }
    # PS 5.1 has no utf8NoBOM encoding enum; write via .NET for a clean JSON file.
    [IO.File]::WriteAllText((Join-Path $stagingRoot 'journal-input.json'),
        ($plan | ConvertTo-Json -Depth 5), (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "[2] staged plan: $($files.Count) changed, $($deleted.Count) deleted"

    # --- 3. run the updater (host pid 0 = skip wait) ---
    # The apphost exe needs its .dll/.json siblings beside it; copy the whole
    # output folder into the sandbox (the real flow copies the single exe into
    # %LOCALAPPDATA% where the framework resolves from the machine-wide runtime).
    $updaterDir = Join-Path $sandboxRoot 'updater'
    New-Item -ItemType Directory -Force -Path $updaterDir | Out-Null
    Copy-Item -Path (Join-Path (Split-Path -Parent $UpdaterExe) '*') -Destination $updaterDir -Force
    $updaterCopy = Join-Path $updaterDir 'PaperTodoUpdater.exe'
    $journalPath = Join-Path $appDir 'update-journal.json'

    # A background watcher performs the handshake the new version would: as soon
    # as the journal reaches "applied", flip it to "handshake-ok".
    $watch = Start-Job -ArgumentList $journalPath -ScriptBlock {
        param($jp)
        $deadline = (Get-Date).AddSeconds(60)
        while ((Get-Date) -lt $deadline) {
            if (Test-Path -LiteralPath $jp) {
                $raw = Get-Content -LiteralPath $jp -Raw -ErrorAction SilentlyContinue
                if ($raw -match '"state":\s*"applied"') {
                    $fixed = $raw -replace '"state":\s*"applied"', '"state": "handshake-ok"'
                    Set-Content -LiteralPath $jp -Value $fixed -Encoding UTF8
                    return 'handshake-ok'
                }
            }
            Start-Sleep -Milliseconds 400
        }
        return 'timeout'
    }

    $p = Start-Process -FilePath $updaterCopy -ArgumentList @(
        $appDir.TrimEnd('\'), $stagingRoot, $manifest.version, '0'
    ) -PassThru -NoNewWindow -Wait
    $handshakeOut = @(Receive-Job -Job $watch -Wait)
    $handshake = if ($handshakeOut) { $handshakeOut[-1].Trim() } else { '' }
    Write-Host "[3] updater exit=$($p.ExitCode), handshake=$handshake"

    # --- 4. assertions ---
    $fail = @()
    if ($p.ExitCode -ne 0) { $fail += "updater exited $($p.ExitCode)" }
    if ($handshake -ne 'handshake-ok') { $fail += "handshake not reached: $handshake" }
    $leftoverOld = @(Get-ChildItem $appDir -Recurse -Filter '*.old' -File)
    if ($leftoverOld.Count -gt 0) { $fail += "$($leftoverOld.Count) .old backups left" }
    if (Test-Path $journalPath) { $fail += 'journal left behind' }

    foreach ($f in $manifest.files) {
        $live = Join-Path $appDir $f.path
        if (-not (Test-Path -LiteralPath $live)) {
            $fail += "missing after update: $($f.path)"; continue
        }
        $hash = (Get-FileHash -LiteralPath $live -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hash -ne $f.sha256) { $fail += "hash mismatch: $($f.path)" }
    }
    foreach ($d in $deleted) {
        if (Test-Path -LiteralPath (Join-Path $appDir $d)) { $fail += "deleted file still present: $d" }
    }

    if ($fail.Count) {
        Write-Host "FAIL:"; $fail | ForEach-Object { Write-Host "  - $_" }
        exit 1
    }
    Write-Host "[4] PASS: $($manifest.files.Count) files verified, $changed replaced, $($deleted.Count) deleted"
    exit 0
}
finally {
    # PS 5.1 raises ParameterBindingValidationError on a null Job even with
    # -ErrorAction SilentlyContinue; guard on the variable instead.
    if ($watch) {
        try { Stop-Job $watch -ErrorAction SilentlyContinue } catch { }
        try { Remove-Job $watch -Force -ErrorAction SilentlyContinue } catch { }
    }
    Remove-Item -LiteralPath $sandboxRoot -Recurse -Force -ErrorAction SilentlyContinue
}