using System;
using System.Threading.Tasks;

namespace YesMusic.Util
{
    public static class UiGuard
    {
        private static App appInstance;

        public static void Init(App app)
        {
            appInstance = app;
        }

        public static void Run(string where, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Tizen.Log.Error("YesMusic", "Error in " + where + ": " + e);
                if (BugReport.CoreLoaded) NativeCore.Log("Error in " + where + ": " + e);
                appInstance?.ShowError(where, e);
            }
        }

        public static void Fire(string where, Func<Task> action)
        {
            Task.Run(async () =>
            {
                try
                {
                    await action();
                }
                catch (Exception e)
                {
                    Tizen.Log.Error("YesMusic", "Async error in " + where + ": " + e);
                    if (BugReport.CoreLoaded) NativeCore.Log("Async error in " + where + ": " + e);
                }
            });
        }

        public static void Tick(string where, Func<bool> action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Tizen.Log.Error("YesMusic", "Tick error in " + where + ": " + e);
            }
        }
    }
}


