using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace YesMusic.Ui
{
    public static class Widgets
    {
        public static TextLabel Label(string text, float pixelSize, Color color, int width = 0, int height = 0, bool ellipsis = true)
        {
            var label = new TextLabel(text)
            {
                TextColor = color,
                PixelSize = pixelSize,
                Ellipsis = ellipsis,
            };
            if (width > 0)
            {
                label.Size = new Size(width, height > 0 ? height : pixelSize * 1.5f);
            }
            else
            {
                label.WidthResizePolicy = ResizePolicyType.UseNaturalSize;
                label.HeightResizePolicy = ResizePolicyType.UseNaturalSize;
            }
            return label;
        }

        public static bool NeedsScroll(string text, float fontSize, int availableWidth)
        {
            if (string.IsNullOrEmpty(text)) return false;
            float approxWidth = 0;
            foreach (char c in text)
            {
                if (c > 127) approxWidth += fontSize * 0.88f;
                else if (char.IsUpper(c) || c == 'w' || c == 'm' || c == '@' || c == '%') approxWidth += fontSize * 0.72f;
                else if (c == 'i' || c == 'l' || c == 'j' || c == 't' || c == ' ' || c == '.' || c == ',' || c == ':' || c == ';') approxWidth += fontSize * 0.32f;
                else approxWidth += fontSize * 0.54f;
            }
            return approxWidth > availableWidth;
        }

        public static void EnableMarquee(TextLabel label, bool enable, int speed = 55)
        {
            if (label == null) return;
            label.EnableAutoScroll = enable;
            if (enable)
            {
                label.MultiLine = false;
                label.AutoScrollSpeed = speed;
                label.AutoScrollLoopCount = -1;
                label.AutoScrollGap = 48;
                label.AutoScrollLoopDelay = 1.6f;
                label.Ellipsis = false;
            }
            else
            {
                label.Ellipsis = true;
            }
        }

        private static readonly System.Reflection.PropertyInfo cornerRadius = typeof(View).GetProperty("CornerRadius");

        public static T Round<T>(T view, float radius) where T : View
        {
            if (cornerRadius == null || !cornerRadius.CanWrite) return view;
            try
            {
                object value = cornerRadius.PropertyType == typeof(float)
                    ? radius
                    : System.Activator.CreateInstance(cornerRadius.PropertyType, radius, radius, radius, radius);
                cornerRadius.SetValue(view, value);
            }
            catch { }
            return view;
        }

        public static View Box(Color color, int width, int height)
        {
            return new View { BackgroundColor = color, Size = new Size(width, height) };
        }

        public static void SetVisible(View view, bool visible)
        {
            if (visible) view.Show(); else view.Hide();
        }

        public static View Spinner(int size, Color color, out Animation spin)
        {
            var ring = new View { Size = new Size(size, size), PivotPoint = Tizen.NUI.PivotPoint.Center, PositionUsesPivotPoint = true };
            const int Dots = 10;
            int dot = size / 7;
            float r = size / 2f - dot;
            for (int i = 0; i < Dots; i++)
            {
                double a = 2 * System.Math.PI * i / Dots;
                var d = new View
                {
                    Size = new Size(dot, dot),
#pragma warning disable CS0618
                    BackgroundColor = new Color(color.R, color.G, color.B, 0.15f + 0.85f * i / (Dots - 1)),
#pragma warning restore CS0618
                    Position = new Position(size / 2f + r * (float)System.Math.Cos(a) - dot / 2f, size / 2f + r * (float)System.Math.Sin(a) - dot / 2f),
                    PositionUsesPivotPoint = false,
                };
                Round(d, dot / 2f);
                ring.Add(d);
            }
            spin = new Animation(900) { Looping = true };
            spin.AnimateBy(ring, "Orientation", new Rotation(new Radian(new Degree(360f)), PositionAxis.Z));
            spin.Play();
            return ring;
        }

        public static ImageView Icon(string name, int size, Color color = null)
        {
            int px = System.Math.Max(48, size * 2);
            var iv = new ImageView
            {
                ResourceUrl = Theme.Icon(name),
                Size = new Size(size, size),
                DesiredWidth = px,
                DesiredHeight = px
            };
            if (color != null) iv.Color = color;
            return iv;
        }

        public static ImageView Artwork(int width, int height, float radius = 0f, Color bg = null)
        {
            int pxW = System.Math.Min(1080, System.Math.Max(128, width * 2));
            int pxH = System.Math.Min(1080, System.Math.Max(128, height * 2));
            var iv = new ImageView
            {
                Size = new Size(width, height),
                FittingMode = FittingModeType.ScaleToFill,
                DesiredWidth = pxW,
                DesiredHeight = pxH,
            };
            if (bg != null) iv.BackgroundColor = bg;
            if (radius > 0f) Round(iv, radius);
            return iv;
        }

        public static View Rounded(Color color, int width, int height, float radius)
        {
            return Round(new View { BackgroundColor = color, Size = new Size(width, height) }, radius);
        }

        public static View CreateFocusBorder(int width, int height, float radius = 20f)
        {
            return CreateFocusBorder(width, height, radius, Theme.FocusRingCyan, null);
        }

        public static View CreateFocusBorder(int width, int height, float radius, Color borderColor, Color innerColor = null)
        {
            var outer = Rounded(borderColor ?? Theme.FocusRingCyan, width + 6, height + 6, radius + 2f);
            outer.Position = new Position(-3, -3);
            var inner = Rounded(innerColor ?? Theme.SurfaceFocused, width, height, radius);
            inner.Position = new Position(3, 3);
            outer.Add(inner);
            outer.Hide();
            return outer;
        }

        public static View PillBadge(string text, Color textColor, Color bgColor, float radius = 10f, float fontSize = 13f)
        {
            int textW = System.Math.Max(50, text.Length * (int)(fontSize * 0.72f) + 20);
            int badgeH = (int)(fontSize * 1.8f);
            var badge = Rounded(bgColor, textW, badgeH, radius);
            var label = Label(text, fontSize, textColor, textW, badgeH, ellipsis: false);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            badge.Add(label);
            return badge;
        }

        public static View Switch(bool on)
        {
            var track = Rounded(Theme.SurfaceHigh, 72, 40, 20);
            var knob = Rounded(Theme.Text, 30, 30, 15);
            knob.Position = new Position(5, 5);
            track.Add(knob);
            SetSwitch(track, on);
            return track;
        }

        public static void SetSwitch(View track, bool on)
        {
            track.BackgroundColor = on ? Theme.AccentPink : new Color(0.28f, 0.32f, 0.42f, 1f);
            track.GetChildAt(0).PositionX = on ? 37 : 5;
        }

        public class PillButton : View
        {
            private readonly TextLabel label;
            private readonly ImageView icon;
            private readonly View focusBorder;

            public PillButton(string text, string iconName, int width, int height = 76)
            {
                Size = new Size(width, height);
                PivotPoint = Tizen.NUI.PivotPoint.Center;
                PositionUsesPivotPoint = false;
                Round(this, height / 2f);
                focusBorder = CreateFocusBorder(width, height, (int)(height / 2f), Theme.FocusRingCyan, Theme.AccentPink);
                focusBorder.Hide();
                Add(focusBorder);

                int x = 34;
                if (iconName != null)
                {
                    icon = Icon(iconName, 40, Color.White);
                    icon.Position = new Position(28, (height - 40) / 2);
                    Add(icon);
                    x = 80;
                }
                label = Label(text, Theme.BodySize + 2, Theme.Text, width - x - 24, height);
                label.VerticalAlignment = VerticalAlignment.Center;
                label.Position = new Position(x, 0);
                Add(label);
                SetFocused(false);
            }

            public string Text { get => label.Text; set => label.Text = value; }

            public void SetFocused(bool focused)
            {
                if (focusBorder != null)
                {
                    if (focused) focusBorder.Show();
                    else focusBorder.Hide();
                }
                BackgroundColor = focused ? Theme.AccentPink : Theme.SurfaceHigh;
                label.TextColor = Color.White;
                Scale = focused ? new Vector3(1.05f, 1.05f, 1f) : Vector3.One;
            }
        }

        public static string Wrap(string text, int max)
        {
            var sb = new System.Text.StringBuilder();
            foreach (string paragraph in text.Split('\n'))
            {
                int line = 0;
                foreach (string word in paragraph.Split(' '))
                {
                    if (word.Length == 0) continue;
                    if (line + word.Length > max) { sb.AppendLine(); line = 0; }
                    else if (line > 0) { sb.Append(' '); line++; }
                    sb.Append(word);
                    line += word.Length;
                }
                if (paragraph != text.Split('\n')[text.Split('\n').Length - 1]) sb.AppendLine();
            }
            return sb.ToString();
        }

        public static Animation Slide(View view, float x, float y, Animation previous, int ms = 180)
        {
            previous?.Stop();
            var anim = new Animation(ms);
            var ease = new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseOut);
            anim.AnimateTo(view, "PositionX", x, ease);
            anim.AnimateTo(view, "PositionY", y, ease);
            anim.Play();
            return anim;
        }

        private static int qrSerial;

        // QR code on a white `host` of size x size; replaces the previous code.
        public static void DrawQr(View host, int size, System.Collections.Generic.List<string> rows)
        {
            foreach (View child in new System.Collections.Generic.List<View>(host.Children))
            {
                host.Remove(child);
                child.Dispose();
            }
            if (rows.Count == 0)
            {
                host.Hide();
                return;
            }
            int quiet = 3;
            int module = size / (rows.Count + 2 * quiet);
            int side = module * rows.Count;
            var image = new ImageView { ResourceUrl = WriteQrBitmap(rows, module), Size = new Size(side, side) };
            image.Position = new Position((size - side) / 2, (size - side) / 2);
            host.Add(image);
            host.Show();
        }

        // 24-bit BMP, `module` pixels per module, in the app's cache folder.
        private static string WriteQrBitmap(System.Collections.Generic.List<string> rows, int module)
        {
            string dir = Tizen.Applications.Application.Current.DirectoryInfo.Cache;
            foreach (string old in System.IO.Directory.GetFiles(dir, "qr-*.bmp"))
            {
                try { System.IO.File.Delete(old); } catch { }
            }
            int side = module * rows.Count;
            int stride = (side * 3 + 3) & ~3;
            var bmp = new byte[54 + stride * side];
            void Put(int at, int value)
            {
                System.BitConverter.GetBytes(value).CopyTo(bmp, at);
            }
            bmp[0] = (byte)'B';
            bmp[1] = (byte)'M';
            Put(2, bmp.Length);
            Put(10, 54);
            Put(14, 40);
            Put(18, side);
            Put(22, side);   // positive: rows bottom-up
            bmp[26] = 1;
            bmp[28] = 24;
            Put(34, stride * side);
            for (int py = 0; py < side; py++)
            {
                string row = rows[(side - 1 - py) / module];
                int line = 54 + py * stride;
                for (int px = 0; px < side; px++)
                {
                    byte v = row[px / module] == '1' ? (byte)0 : (byte)255;
                    bmp[line + px * 3] = v;
                    bmp[line + px * 3 + 1] = v;
                    bmp[line + px * 3 + 2] = v;
                }
            }
            string path = System.IO.Path.Combine(dir, "qr-" + ++qrSerial + ".bmp");
            System.IO.File.WriteAllBytes(path, bmp);
            return path;
        }
    }
}
