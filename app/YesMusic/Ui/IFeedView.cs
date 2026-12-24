using System;
using System.Collections.Generic;

namespace YesMusic.Ui
{
    public interface IFeedView
    {
        int Count { get; }
        Data.VideoItem FocusedItem { get; }
        void SetFocused(bool focused);
        bool Move(string key);
        void Wake();
        void RefreshProgress();
        void Refresh();
        (List<Data.VideoItem> upcoming, List<Data.VideoItem> history) GetCurrentQueue();
    }
}
