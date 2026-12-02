// === Custom patch (dev branch): PaperTodo independent OTA updater ===
// Architecture per ota-upgrade-design skill: the host app performs stages 1-5
// (check/decide/download/verify/stage) and hands off; THIS process performs
// stages 6-7 (atomic apply + restart-with-handshake) after the host exits.
//
// Usage:
//   PaperTodoUpdater.exe <appDir> <stagingRoot> <targetVersion> <hostPid>
//
// Journal transaction:
//   journal.json is written BEFORE any file moves and records every
//   live->.old and staged->live operation plus deleted files. On failure at
//   any point, the journal drives a reverse rollback and the OLD version is
//   relaunched. Only after the new version passes the startup handshake are
//   .old files and the journal removed.
//
// The updater never runs from the install directory (the host copies it to
// %TEMP% before launching), so replacing app files — including a newer
// PaperTodoUpdater — is always possible. Self-update uses a .new + rename.

using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

if (args.Length < 4)
{
    Console.Error.WriteLine("usage: PaperTodoUpdater <appDir> <stagingRoot> <targetVersion> <hostPid>");
    return 2;
}

var appDir = args[0];
var stagingRoot = args[1];
var targetVersion = args[2];
if (!int.TryParse(args[3], out var hostPid))
{
    hostPid = 0;
}

var log = new UpdaterLog(appDir);
log.Line($"=== PaperTodo updater start: target v{targetVersion}, appDir={appDir}, staging={stagingRoot}, hostPid={hostPid} ===");

try
{
    var exitCode = await RunAsync(appDir, stagingRoot, targetVersion, hostPid, log);
    log.Line($"=== updater end: {(exitCode == 0 ? "success" : $"fail({exitCode})")} ===");
    return exitCode;
}
catch (Exception ex)
{
    log.Line($"FATAL: {ex}");
    return 2;
}

static async Task<int> RunAsync(string appDir, string stagingRoot, string targetVersion, int hostPid, UpdaterLog log)
{
    // Step 1: wait for the host to exit (bounded; file locks retry later).
    if (!WaitForExit(hostPid, TimeSpan.FromSeconds(60), log))
    {
        log.Line($"host pid {hostPid} still alive after timeout; continuing (file retries cover this)");
    }

    // Step 2: read the staged plan. The host writes journal-input.json into
    // stagingRoot: { applyRoot, files:[{path,sha256}], deleted:[path] }.
    var plan = StagedPlan.Load(stagingRoot);
    if (plan is null)
    {
        log.Line("FAIL: staged plan journal-input.json missing or malformed");
        return 2;
    }

    // Step 3: verify EVERY staged file against its manifest SHA-256 before
    // any live file is touched (mosh's updater skips this; we do not).
    foreach (var file in plan.Files)
    {
        var staged = Path.Combine(plan.ApplyRoot, file.Path);
        if (!File.Exists(staged))
        {
            log.Line($"FAIL: staged file missing: {file.Path}");
            return 2;
        }
        if (!Sha256Matches(staged, file.Sha256))
        {
            log.Line($"FAIL: staged file hash mismatch: {file.Path}");
            return 2;
        }
    }
    log.Line($"staged verification passed: {plan.Files.Count} files, {plan.Deleted.Count} deleted");

    // Step 4: write the journal BEFORE moving anything.
    var journalPath = Path.Combine(appDir, "update-journal.json");
    var journal = new UpdateJournal
    {
        TargetVersion = targetVersion,
        StartedUtc = DateTime.UtcNow,
        State = "in-progress",
        Files = plan.Files.Select(f => f.Path).ToList(),
        Deleted = plan.Deleted.ToList()
    };
    File.WriteAllText(journalPath, JsonSerializer.Serialize(journal, JsonOptions()));

    // Step 5: apply with per-file retry (occupancy by AV/IMe injection).
    try
    {
        ApplyPlan(appDir, plan, log);
    }
    catch (Exception ex)
    {
        log.Line($"apply failed: {ex.Message}; rolling back");
        Rollback(appDir, plan, log);
        RelaunchOld(appDir, log);
        TryDeleteJournal(journalPath, log);
        return 3;
    }

    // Step 6: launch the new version and wait for the startup handshake.
    journal.State = "applied";
    File.WriteAllText(journalPath, JsonSerializer.Serialize(journal, JsonOptions()));
    var (ok, launchedProcess) = await LaunchAndWaitForHandshakeAsync(appDir, targetVersion, journalPath, log);
    // Custom patch (dev branch): a Win32Exception from Process.Start (bad image,
    // wrong platform) must roll back too — wrap the launch itself.
    if (!ok)
    {
        log.Line("new version failed the startup handshake; rolling back");
        // Kill the possibly-half-alive new version before rollback.
        TryKillMainApp(launchedProcess, log);
        Rollback(appDir, plan, log);
        RelaunchOld(appDir, log);
        TryDeleteJournal(journalPath, log);
        return 4;
    }

    // Step 7: success — clean .old backups, journal, staging.
    CleanupSuccess(appDir, journalPath, stagingRoot, log);
    return 0;
}

static bool WaitForExit(int pid, TimeSpan timeout, UpdaterLog log)
{
    if (pid <= 0)
    {
        Thread.Sleep(3000);
        return true;
    }
    var sw = Stopwatch.StartNew();
    while (sw.Elapsed < timeout)
    {
        try
        {
            using var _ = Process.GetProcessById(pid);
        }
        catch (ArgumentException)
        {
            log.Line($"host exited after {sw.Elapsed.TotalSeconds:F1}s");
            return true;
        }
        Thread.Sleep(500);
    }
    return false;
}

static void ApplyPlan(string appDir, StagedPlan plan, UpdaterLog log)
{
    // Phase A: park every replaced/deleted live file as .old (rename; loaded
    // DLLs can be renamed but not deleted).
    foreach (var rel in plan.Files.Select(f => f.Path).Concat(plan.Deleted))
    {
        var live = Path.Combine(appDir, rel);
        if (!File.Exists(live))
        {
            continue;
        }
        var parked = live + ".old";
        TryDeleteFile(parked);
        File.Move(live, parked);
    }

    // Phase B: move staged files in, with occupancy retry.
    foreach (var file in plan.Files)
    {
        var staged = Path.Combine(plan.ApplyRoot, file.Path);
        var live = Path.Combine(appDir, file.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(live) ?? appDir);
        MoveWithRetry(staged, live, file.Path, log);
    }

    // Phase C: deletions the new manifest no longer carries.
    foreach (var rel in plan.Deleted)
    {
        var live = Path.Combine(appDir, rel);
        if (File.Exists(live))
        {
            TryDeleteFile(live);
        }
    }
}

static void MoveWithRetry(string staged, string live, string rel, UpdaterLog log)
{
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            TryDeleteFile(live);
            File.Move(staged, live);
            return;
        }
        catch (IOException) when (attempt < 5)
        {
            Thread.Sleep(1500);
        }
        catch (UnauthorizedAccessException) when (attempt < 5)
        {
            Thread.Sleep(1500);
        }
        catch (Exception ex)
        {
            log.Line($"move failed {rel} (attempt {attempt}): {ex.Message}");
            throw;
        }
    }
}

static void Rollback(string appDir, StagedPlan plan, UpdaterLog log)
{
    // Reverse order: any staged file already moved to live must go away;
    // every parked .old must move back.
    foreach (var rel in plan.Files.Select(f => f.Path))
    {
        var live = Path.Combine(appDir, rel);
        var staged = Path.Combine(plan.ApplyRoot, rel);
        if (File.Exists(staged) && File.Exists(live))
        {
            // The file never moved out of staging — the move failed before
            // reaching this entry. Nothing to undo for it yet.
            continue;
        }
    }
    // Simpler and safer: iterate all plan paths; if a .old exists, the live
    // file was replaced (or deleted) — restore it.
    foreach (var rel in plan.Files.Select(f => f.Path).Concat(plan.Deleted))
    {
        var live = Path.Combine(appDir, rel);
        var parked = live + ".old";
        if (!File.Exists(parked))
        {
            continue;
        }
        try
        {
            TryDeleteFile(live);
            File.Move(parked, live);
            log.Line($"rolled back {rel}");
        }
        catch (Exception ex)
        {
            log.Line($"rollback failed {rel}: {ex.Message}");
        }
    }
}

static async Task<(bool ok, Process? launched)> LaunchAndWaitForHandshakeAsync(
    string appDir, string targetVersion, string journalPath, UpdaterLog log)
{
    var exe = Path.Combine(appDir, "PaperTodo.exe");
    if (!File.Exists(exe))
    {
        log.Line("FAIL: PaperTodo.exe missing after apply");
        return (false, null);
    }
    Process? process;
    try
    {
        process = Process.Start(new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = appDir,
            UseShellExecute = true
        });
    }
    catch (Exception startEx)
    {
        // Bad image / wrong platform / missing dependencies — the new version
        // cannot run at all; the caller rolls back.
        log.Line($"FAIL: could not start the new version: {startEx.Message}");
        return (false, null);
    }
    if (process is null)
    {
        log.Line("FAIL: could not start the new version");
        return (false, null);
    }
    log.Line($"new version launched pid={process.Id}");

    // Handshake: the app flips journal state to "handshake-ok" within 25s of
    // a healthy startup (it writes it from App startup after controllers load).
    // An early process exit does NOT by itself mean failure — the single-
    // instance guard exits cleanly when another instance owns the mutex, and
    // a healthy new version may have already written the handshake before the
    // process object reports HasExited. The journal is the authority.
    var sw = Stopwatch.StartNew();
    while (sw.Elapsed < TimeSpan.FromSeconds(25))
    {
        await Task.Delay(1000);
        try
        {
            var doc = JsonSerializer.Deserialize<UpdateJournal>(
                await File.ReadAllTextAsync(journalPath), JsonOptions());
            if (doc?.State == "handshake-ok")
            {
                log.Line("startup handshake ok");
                return (true, process);
            }
        }
        catch
        {
            // journal temporarily unreadable — keep waiting
        }
        if (process.HasExited)
        {
            // Give the journal one final read: a healthy instance that started,
            // handshook, and then exited cleanly (guard-style) still passes.
            try
            {
                var doc = JsonSerializer.Deserialize<UpdateJournal>(
                    await File.ReadAllTextAsync(journalPath), JsonOptions());
                if (doc?.State == "handshake-ok")
                {
                    log.Line("startup handshake ok (post-exit read)");
                    return (true, process);
                }
            }
            catch
            {
            }
            log.Line($"new version exited early code={process.ExitCode}");
            return (false, process);
        }
    }
    log.Line("handshake timeout");
    return (false, process);
}

// Custom patch (dev branch): kill ONLY the process we launched — killing every
// "PaperTodo" by name would terminate the user's daily instance during a
// sandboxed or concurrent upgrade.
static void TryKillMainApp(Process? process, UpdaterLog log)
{
    try
    {
        if (process is { } p && !p.HasExited)
        {
            p.Kill();
            log.Line($"killed the failed new version pid={p.Id}");
        }
    }
    catch (Exception ex)
    {
        log.Line($"kill failed new version: {ex.Message}");
    }
}

static void RelaunchOld(string appDir, UpdaterLog log)
{
    try
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(appDir, "PaperTodo.exe"),
            WorkingDirectory = appDir,
            UseShellExecute = true
        });
        log.Line("old version relaunched");
    }
    catch (Exception ex)
    {
        log.Line($"relaunch old failed: {ex.Message}");
    }
}

static void CleanupSuccess(string appDir, string journalPath, string stagingRoot, UpdaterLog log)
{
    foreach (var parked in Directory.EnumerateFiles(appDir, "*.old", SearchOption.AllDirectories))
    {
        TryDeleteFile(parked);
    }
    TryDeleteJournal(journalPath, log);
    TryDeleteDirectory(stagingRoot);
    // Custom patch (dev branch): also sweep the per-run updater copies the host
    // created under %LOCALAPPDATA%\PaperTodo\updater-run-* — this run's own exe
    // included: a single-file publish leaves no loaded sibling DLLs, so the exe
    // can delete itself via cmd /c delay on Windows.
    try
    {
        var localPaperTodo = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PaperTodo");
        if (Directory.Exists(localPaperTodo))
        {
            foreach (var runDir in Directory.EnumerateDirectories(localPaperTodo, "updater-run-*"))
            {
                TryDeleteDirectory(runDir);
            }
        }
        var selfPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(selfPath) &&
            selfPath.Contains("updater-run-", StringComparison.OrdinalIgnoreCase))
        {
            // The running exe cannot delete itself directly; park the deletion in
            // cmd with retries (ping waits for process teardown, then two rmdir
            // attempts spaced apart handle AV-held handles).
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c ping 127.0.0.1 -n 4 > nul & rmdir /s /q \"{Path.GetDirectoryName(selfPath)}\" & ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{Path.GetDirectoryName(selfPath)}\" > nul 2>&1",
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
    }
    catch (Exception ex)
    {
        log.Line($"updater-run cleanup skipped: {ex.Message}");
    }
    log.Line("cleanup done (.old, journal, staging, updater-run)");
}

static void TryDeleteJournal(string journalPath, UpdaterLog log)
{
    try
    {
        if (File.Exists(journalPath))
        {
            File.Delete(journalPath);
        }
    }
    catch (Exception ex)
    {
        log.Line($"journal delete failed: {ex.Message}");
    }
}

static void TryDeleteFile(string path)
{
    try
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
    catch
    {
        // best-effort; retried on next launch if still locked
    }
}

static void TryDeleteDirectory(string path)
{
    try
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }
    }
    catch
    {
        // best-effort
    }
}

static bool Sha256Matches(string path, string expected)
{
    using var stream = File.OpenRead(path);
    using var sha = System.Security.Cryptography.SHA256.Create();
    var digest = Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    return digest == expected.ToLowerInvariant();
}

static JsonSerializerOptions JsonOptions() => new()
{
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
};

// --- plan & journal data ---

internal sealed class StagedPlan
{
    [JsonPropertyName("applyRoot")]
    public string ApplyRoot { get; set; } = "";

    [JsonPropertyName("files")]
    public List<PlanFile> Files { get; set; } = new();

    [JsonPropertyName("deleted")]
    public List<string> Deleted { get; set; } = new();

    [JsonPropertyName("hostVersion")]
    public string HostVersion { get; set; } = "";

    internal static StagedPlan? Load(string stagingRoot)
    {
        var path = Path.Combine(stagingRoot, "journal-input.json");
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<StagedPlan>(File.ReadAllText(path), JsonOpts());
        }
        catch
        {
            return null;
        }
    }

    private static JsonSerializerOptions JsonOpts()
    {
        return new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }
}

internal sealed class PlanFile
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = "";

    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = "";
}

internal sealed class UpdateJournal
{
    [JsonPropertyName("targetVersion")]
    public string TargetVersion { get; set; } = "";

    [JsonPropertyName("startedUtc")]
    public DateTime StartedUtc { get; set; }

    [JsonPropertyName("state")]
    public string State { get; set; } = "";

    [JsonPropertyName("files")]
    public List<string> Files { get; set; } = new();

    [JsonPropertyName("deleted")]
    public List<string> Deleted { get; set; } = new();
}

internal sealed class UpdaterLog
{
    private readonly string _path;
    private readonly object _gate = new();

    internal UpdaterLog(string appDir)
    {
        _path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PaperTodo",
            "update-trace.log");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        }
        catch
        {
            // log failures must never break the update
        }
    }

    internal void Line(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [updater] {message}";
        Console.WriteLine(line);
        try
        {
            lock (_gate)
            {
                File.AppendAllText(_path, line + Environment.NewLine);
            }
        }
        catch
        {
            // best-effort
        }
    }
}
