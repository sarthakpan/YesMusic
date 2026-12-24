using System;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using Tizen.Applications;

namespace YesMusic.Util
{
    public static class Theme
    {
        public static Color Background => YesMusic.Ui.Theme.Background;
        public static Color Scrim => YesMusic.Ui.Theme.Scrim;
        public static Color GlassCard => YesMusic.Ui.Theme.CardBg;
        public static Color GlassCardFocused => YesMusic.Ui.Theme.CardInfoFocused;
        public static Color GlassButton => YesMusic.Ui.Theme.GlassButton;
        public static Color GlassButtonFocused => YesMusic.Ui.Theme.GlassButtonFocused;
        public static Color Accent => YesMusic.Ui.Theme.Accent;
        public static Color Text => YesMusic.Ui.Theme.Text;
        public static Color TextMuted => YesMusic.Ui.Theme.TextMuted;
        public static Color CardInfoFocused => YesMusic.Ui.Theme.CardInfoFocused;
        public static Color CardTextFocused => YesMusic.Ui.Theme.CardTextFocused;

        public const int RailWidth = 110;
        public const int RowHeight = 340;
        public const int CardW = 280;
        public const int CardH = 210;

        public const int TitleSize = 36;
        public const int BodySize = 26;
        public const int SmallSize = 20;

        public static string Icon(string name) => System.IO.Path.Combine(Application.Current.DirectoryInfo.Resource, "icons", name + ".png");
        public static string Image(string name) => System.IO.Path.Combine(Application.Current.DirectoryInfo.Resource, name + ".png");

        private static readonly System.Reflection.PropertyInfo cornerRadiusProp = typeof(View).GetProperty("CornerRadius");

        public static void Round(View view, float radius)
        {
            if (cornerRadiusProp == null) return;
            try
            {
                if (cornerRadiusProp.PropertyType == typeof(Vector4))
                    cornerRadiusProp.SetValue(view, new Vector4(radius, radius, radius, radius));
                else
                    cornerRadiusProp.SetValue(view, radius);
            }
            catch (Exception) { }
        }

        public static View Box(Color color, int w, int h)
        {
            return new View { BackgroundColor = color, Size = new Size(w, h) };
        }

        public static TextLabel Label(string text, int size, Color color, int w = 0, int h = 0)
        {
            var l = new TextLabel
            {
                Text = text,
                PointSize = size,
                TextColor = color,
                FontFamily = "Samsung One 400",
            };
            if (w > 0 || h > 0) l.Size = new Size(w, h);
            return l;
        }

        public static View Rounded(Color color, int w, int h, float radius)
        {
            var v = new View { BackgroundColor = color, Size = new Size(w, h) };
            Round(v, radius);
            return v;
        }
    }
}


