using System;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace YesMusic.Ui
{
    // Launch screen over the home screen: the Î© on black, the play triangle popping into it, then a fade once
    // the home rows are on screen (or after MaxMs). It starts exactly like shared/res/splash.png, which the
    // platform shows while the app process starts, so the hand-over is invisible.
    // Seamless, fluid boot experience: Starts 1:1 identical to shared/res/splash.png (1920x1080 with 240x240 centered logo)
    // with zero pop-in or resize jumps, featuring an ambient glowing pulse, dancing audio equalizer waves, and smooth cross-fade.
    public class Splash : View
    {
        private const int LogoSize = 240;
        private const int MinMs = 900;
        private const int MaxMs = 5000;

        private readonly Func<bool> ready;
        private readonly long start = Environment.TickCount;
        private readonly View halo;
        private readonly ImageView logo;
        private readonly TextLabel brandLabel, taglineLabel;
        private readonly View[] waveBars = new View[5];
        private Animation haloAnim, logoBreath, waveAnim, textFade, fade;
        private Timer poll;

        public event Action Closed;

        public Splash(Func<bool> ready)
        {
            this.ready = ready;
            Size = new Size(1920, 1080);
            BackgroundColor = Theme.Background;

            // Ambient background halo behind the logo
            halo = Widgets.Rounded(Theme.AccentGlow, 260, 260, 130);
            halo.Position = new Position((1920 - 260) / 2, (1080 - 260) / 2);
            halo.Opacity = 0.35f;
            Add(halo);

            // Centered Logo: Crisp vector YesMusic icon matching splash.svg
            logo = new ImageView
            {
                ResourceUrl = Theme.Image("yesmusic.svg"),
                Size = new Size(LogoSize, LogoSize),
                DesiredWidth = 480,
                DesiredHeight = 480,
                Position = new Position((1920 - LogoSize) / 2, (1080 - LogoSize) / 2),
                Scale = new Vector3(1f, 1f, 1f),
            };
            Add(logo);

            // 5 Audio Equalizer Waveform Bars (Unique Music Aesthetic)
            int waveW = 5 * 14;
            int startX = (1920 - waveW) / 2;
            int waveY = 690;
            Color[] barColors = { Theme.Accent, Theme.AccentPurple, Theme.Accent, Theme.AccentPurple, Theme.Accent };
            for (int i = 0; i < 5; i++)
            {
                var bar = Widgets.Rounded(barColors[i], 6, 20, 3);
                bar.Position = new Position(startX + i * 14, waveY);
                bar.Opacity = 0.85f;
                Add(bar);
                waveBars[i] = bar;
            }

            // Brand Title & Tagline
            brandLabel = Widgets.Label("YesMusic", 28, Theme.Text, 400, 34);
            brandLabel.HorizontalAlignment = HorizontalAlignment.Center;
            brandLabel.Position = new Position((1920 - 400) / 2, 725);
            brandLabel.Opacity = 0f;
            Add(brandLabel);

            taglineLabel = Widgets.Label(I18n.T("Stream Your Vibe"), 17, Theme.TextDim, 400, 26);
            taglineLabel.HorizontalAlignment = HorizontalAlignment.Center;
            taglineLabel.Position = new Position((1920 - 400) / 2, 762);
            taglineLabel.Opacity = 0f;
            Add(taglineLabel);

            StartAnimations();

            poll = new Timer(100);
            poll.Tick += (s, e) => UiGuard.Tick("Splash.Check", Check);
            poll.Start();
        }

        private void StartAnimations()
        {
            // Subtle breathing glow animation
            haloAnim = new Animation(1600);
            haloAnim.AnimateTo(halo, "Opacity", 0.75f, 0, 800, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseInOutSine));
            haloAnim.AnimateTo(halo, "Opacity", 0.35f, 800, 1600, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseInOutSine));
            haloAnim.Looping = true;
            haloAnim.Play();

            // Subtle organic breath scale on logo
            logoBreath = new Animation(2000);
            logoBreath.AnimateTo(logo, "Scale", new Vector3(1.035f, 1.035f, 1f), 0, 1000, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseInOutSine));
            logoBreath.AnimateTo(logo, "Scale", new Vector3(1f, 1f, 1f), 1000, 2000, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseInOutSine));
            logoBreath.Looping = true;
            logoBreath.Play();

            // Dancing audio waveform equalizer animation
            waveAnim = new Animation(900);
            for (int i = 0; i < 5; i++)
            {
                int delay = i * 90;
                int dur = 400;
                waveAnim.AnimateTo(waveBars[i], "SizeHeight", 34f, delay, delay + dur, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseInOutSine));
                waveAnim.AnimateTo(waveBars[i], "SizeHeight", 10f, delay + dur, delay + dur * 2, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseInOutSine));
            }
            waveAnim.Looping = true;
            waveAnim.Play();

            // Elegant text fade in
            textFade = new Animation(600);
            textFade.AnimateTo(brandLabel, "Opacity", 1f, 200, 600, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseOut));
            textFade.AnimateTo(taglineLabel, "Opacity", 0.9f, 300, 600, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseOut));
            textFade.Play();
        }

        private bool Check()
        {
            long elapsed = Environment.TickCount - start;
            if (elapsed >= MaxMs || (elapsed >= MinMs && ready()))
            {
                poll?.Stop();
                poll = null;
                Close();
                return false;
            }
            return true;
        }

        private void Close()
        {
            Closed?.Invoke();
            fade = new Animation(350);
            fade.AnimateTo(this, "Opacity", 0f, new AlphaFunction(AlphaFunction.BuiltinFunctions.EaseOut));
            fade.Finished += (s, e) => UiGuard.Run("Splash.fade", () =>
            {
                haloAnim?.Stop();
                logoBreath?.Stop();
                waveAnim?.Stop();
                textFade?.Stop();
                Unparent();
            });
            fade.Play();
        }
    }
}



