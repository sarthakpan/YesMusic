using System;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using static YesMusic.I18n;

namespace YesMusic.Ui
{
    // Modern iOS / tvOS Glass Card with smooth squircle curvature, translucent surface, and subtle specular glow
    public class Card : View
    {
        public VideoItem Item { get; private set; }
        public bool Filled { get; private set; }

        private readonly int width, thumbH;
        private readonly View glow;
        private readonly View focusRing;
        private readonly View frame;
        private readonly ImageView thumb;
        private readonly TextLabel title, meta;
        private readonly TextLabel kindBadge;
        private bool focused;
        private Animation zoom, glowAnim;

        public Card(VideoItem item, int width = Theme.CardWidth)
        {
            Item = item;
            this.width = width;
            thumbH = Theme.ThumbHeight(width);
            Size = new Size(width, Theme.CardHeight(width));
            PivotPoint = Tizen.NUI.PivotPoint.Center;
            PositionUsesPivotPoint = false;

            // 3px Prominent Neon Focus Ring
            focusRing = Widgets.Rounded(Theme.FocusRingCyan, width + 6, Theme.CardHeight(width) + 6, 22);
            focusRing.Position = new Position(-3, -3);
            focusRing.Opacity = 0f;
            Add(focusRing);

            // Ambient glow behind the card for focus state
            glow = Widgets.Rounded(Theme.AccentGlow, width + 14, Theme.CardHeight(width) + 14, 24);
            glow.Position = new Position(-7, -7);
            glow.Opacity = 0f;
            Add(glow);

            // Frosted glass card frame
            frame = Widgets.Rounded(Theme.CardBg, width, Theme.CardHeight(width), 20);
            Add(frame);

            // Thumbnail with squircle corners (crisp high-res aspect-fill)
            thumb = Widgets.Artwork(width - 20, width - 20, 16, Theme.SurfaceHigh);
            thumb.Position = new Position(10, 10);
            if (!string.IsNullOrEmpty(item?.Thumbnail))
            {
                thumb.ResourceUrl = YouTube.UpgradeThumb(item.Thumbnail, item.Id);
            }
            frame.Add(thumb);

            kindBadge = Widgets.Label("", 14, Color.White);
            kindBadge.BackgroundColor = new Color(0.08f, 0.09f, 0.14f, 0.92f);
            Widgets.Round(kindBadge, 8);
            kindBadge.Position = new Position(18, width - 38);
            frame.Add(kindBadge);
            UpdateKindBadge(item);

            title = Widgets.Label(item?.Title ?? "", Theme.BodySize - 3, Theme.Text, width - 24, 42, ellipsis: true);
            title.MultiLine = true;
            title.Position = new Position(12, width + 6);
            frame.Add(title);

            meta = Widgets.Label(item?.Channel ?? "", Theme.SmallSize - 2, Theme.TextDim, width - 24, 26, ellipsis: true);
            meta.Position = new Position(12, width + 50);
            frame.Add(meta);

            Filled = true;
        }

        private void UpdateKindBadge(VideoItem item)
        {
            if (item?.Kind == "playlist" || item?.Kind == "album" || item?.Kind == "mix")
            {
                kindBadge.Text = item.Kind == "album" ? "  ALBUM  " : item.Kind == "mix" ? "  MIX  " : "  PLAYLIST  ";
                kindBadge.Show();
            }
            else if (item?.Kind == "channel")
            {
                kindBadge.Text = "  ARTIST  ";
                kindBadge.Show();
            }
            else
            {
                kindBadge.Hide();
            }
        }

        public void Fill()
        {
            if (!Filled)
            {
                Filled = true;
                if (!string.IsNullOrEmpty(Item?.Thumbnail)) thumb.ResourceUrl = YouTube.UpgradeThumb(Item.Thumbnail, Item.Id);
            }
        }

        public void Rebind(VideoItem item)
        {
            Item = item;
            title.Text = item?.Title ?? "";
            meta.Text = item?.Channel ?? "";
            UpdateKindBadge(item);
            if (!string.IsNullOrEmpty(item?.Thumbnail)) thumb.ResourceUrl = YouTube.UpgradeThumb(item.Thumbnail, item.Id);
            bool scroll = focused && Widgets.NeedsScroll(title.Text, Theme.BodySize - 3, width - 24);
            title.MultiLine = !scroll;
            Widgets.EnableMarquee(title, scroll);
        }

        public void UpdateProgress()
        {
        }

        public void SetFocused(bool isFocused)
        {
            if (focused == isFocused) return;
            focused = isFocused;

            frame.BackgroundColor = focused ? Theme.SurfaceFocused : Theme.CardBg;
            focusRing.Opacity = focused ? 1f : 0f;
            title.TextColor = focused ? Theme.FocusRingCyan : Theme.Text;
            meta.TextColor = focused ? Color.White : Theme.TextDim;
            bool scroll = focused && Widgets.NeedsScroll(title.Text, Theme.BodySize - 3, width - 24);
            title.MultiLine = !scroll;
            Widgets.EnableMarquee(title, scroll);

            zoom?.Stop();
            zoom = new Animation(160);
            float s = focused ? Theme.FocusScale : 1f;
            zoom.AnimateTo(this, "Scale", new Vector3(s, s, 1f), new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseOut));
            zoom.Play();

            glowAnim?.Stop();
            glowAnim = new Animation(160);
            glowAnim.AnimateTo(glow, "Opacity", focused ? 1f : 0f, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseOut));
            glowAnim.Play();

            if (focused) RaiseToTop();
        }
    }
}
