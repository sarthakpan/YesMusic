using Tizen.NUI.BaseComponents;

namespace YesMusic.Ui
{
    public abstract class Screen
    {
        public View Root { get; } = new View { WidthResizePolicy = Tizen.NUI.ResizePolicyType.FillToParent,
                                               HeightResizePolicy = Tizen.NUI.ResizePolicyType.FillToParent };

        protected App App { get; }

        protected Screen(App app)
        {
            App = app;
        }

        public virtual void OnShow() { }
        public virtual void OnHide() { }
        public virtual void OnPause() { }
        public virtual void SyncMiniPlayer() { }

        public abstract bool OnKey(string key);
    }
}
