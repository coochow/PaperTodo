using System.Windows;

namespace PaperTodo;

// === Custom patch (dev branch): OTA self-test driver (P20 release gate) ===
// Boots the real app, then runs the REAL update pipeline against the local
// self-test server (PAPERTODO_OTA_SELFTEST_URL): check → download → verify →
// stage → handoff to PaperTodoUpdater → fast exit. The updater relaunches this
// binary WITHOUT the selftest argument, so the cycle ends with the new
// version running normally and writing its startup handshake.
public sealed partial class AppController
{
    internal void ScheduleOtaSelftestRun()
    {
        _ = Application.Current.Dispatcher.BeginInvoke(
            async () =>
            {
                try
                {
                    // Give startup surface work a moment before the exit races it.
                    await Task.Delay(4000);
                    UpdateService.TraceLog("[selftest] begin: running real update pipeline");
                    var info = await Task.Run(UpdateService.CheckForUpdateAsync);
                    if (info is null)
                    {
                        UpdateService.TraceLog("[selftest] FAIL: check returned no update (server or routing wrong)");
                        return;
                    }
                    UpdateService.TraceLog($"[selftest] update found v{info.Version}; staging");
                    var ok = await Task.Run(() => UpdateService.TryUpdateToAsync(info));
                    UpdateService.TraceLog($"[selftest] TryUpdateToAsync returned {ok}; exiting for the updater");
                    if (ok)
                    {
                        await Task.Delay(300);
                        Exit();
                    }
                }
                catch (Exception ex)
                {
                    UpdateService.TraceLog($"[selftest] FATAL: {ex}");
                }
            },
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
}