using System;
using System.Collections.Generic;

namespace YesMusic.Ui
{
    public static class UiWork
    {
        private static DateTime lastKey = DateTime.Now;
        private static readonly Queue<Action> queue = new Queue<Action>();

        public static DateTime LastKey => lastKey;

        public static void KeyPressed() { lastKey = DateTime.Now; }

        public static bool IdleFor(int ms) => (DateTime.Now - lastKey).TotalMilliseconds >= ms;

        public static void Request(Func<bool> work)
        {
            try { work(); } catch { }
        }

        public static void Cancel(Func<bool> work) { }

        public static void Pump()
        {
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                try { queue.Dequeue()(); } catch { }
            }
        }
    }
}
