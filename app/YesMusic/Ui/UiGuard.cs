using System;
using System.Threading;
using System.Threading.Tasks;

namespace YesMusic.Ui
{
    public static class UiGuard
    {
        private static App app;
        private static SynchronizationContext ui;
        private static int uiThread;

        public static void Init(App owner)
        {
            app = owner;
            ui = SynchronizationContext.Current;
            uiThread = Thread.CurrentThread.ManagedThreadId;
        }

        public static void Run(string where, Action action)
        {
            try { action(); }
            catch (Exception e) { Report(where, e); }
        }

        public static void Post(string where, Action action)
        {
            if (ui != null && Thread.CurrentThread.ManagedThreadId != uiThread)
            {
                ui.Post(_ => Run(where, action), null);
                return;
            }
            Run(where, action);
        }

        public static bool Tick(string where, Func<bool> tick)
        {
            try { return tick(); }
            catch (Exception e) { Report(where, e); return false; }
        }

        public static async void Fire(string where, Func<Task> start)
        {
            try { await start(); }
            catch (Exception e) { Report(where, e); }
        }

        public static void Report(string where, Exception e)
        {
            string text = where + ": " + e.Message;
            try { Tizen.Log.Error("YesMusic", "UI error in " + text); } catch { }
            try { if (BugReport.CoreLoaded) NativeCore.Log("UI error in " + where + ": " + e); } catch { }
            if (app == null) return;
            if (ui != null && Thread.CurrentThread.ManagedThreadId != uiThread)
            {
                ui.Post(_ => app.ShowError(where, e), null);
                return;
            }
            app.ShowError(where, e);
        }
    }
}
