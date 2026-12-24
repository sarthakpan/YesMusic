using System;
using System.IO;

namespace YesMusic.Util
{
    public static class BugReport
    {
        public static bool CoreLoaded;
        private static string dataDir;

        public static void Init(string dir)
        {
            dataDir = dir;
        }

        public static string Describe(Exception e)
        {
            return e.GetType().FullName + ": " + e.Message + "\n\n" + e.StackTrace;
        }

        public static string TakeCrash()
        {
            try
            {
                string path = Path.Combine(dataDir, "crash.txt");
                if (File.Exists(path))
                {
                    string text = File.ReadAllText(path);
                    File.Delete(path);
                    return text;
                }
            }
            catch (Exception) { }
            return null;
        }
    }
}


