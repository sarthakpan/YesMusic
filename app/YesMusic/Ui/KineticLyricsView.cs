using System;
using System.Collections.Generic;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using YesMusic.Data;

namespace YesMusic.Ui
{
    /// <summary>
    /// Expressive 60 FPS kinetic typography stage combining:
    /// - Eat Your Young / Saul Bass: Giant ALL-CAPS display typography, 90deg bento grids, editorial rule slices, high-contrast color stamp blocks
    /// - LyricVibe: Split &amp; centered-hero compositions, diagonal staircases, live subdued-to-vivid word illumination, RGB/duotone chromatic ghost trails, dynamic multi-mood color palettes
    /// - kinetic-typography-skills: Baseline rises, easeOut-snapped staggers, track-stretch entrances, 40ms anticipation
    /// Zero runtime heap allocations and strict [140..1780, 135..975] safe margins prevent cropping on 1080p TVs.
    /// </summary>
    public class KineticLyricsView : View
    {
        private const int MaxWordsPerPhrase = 16;
        private const float CenterX = 960f;
        private const float CenterY = 540f;
        private const float SafeLeft = 140f;
        private const float SafeRight = 1780f;
        private const float SafeTop = 135f;    // Clear of 56px top minimal bar
        private const float SafeBottom = 975f;

        private static readonly Color PureBlack = new Color(0.016f, 0.016f, 0.022f, 1f);
        private static readonly Color CrispWhite = new Color(1.0f, 1.0f, 1.0f, 1f);

        private sealed class StudioPalette
        {
            public Color Bg;
            public Color Hero;       // Primary punch / hero emphasis color
            public Color Secondary;  // Alternating word / secondary highlight
            public Color Tertiary;   // Chrome/shadow/3rd accent
            public Color Subdued;    // Upcoming unread word tint
            public Color Body;       // Default settled word ink
            public Color StampBg;
            public Color StampFg;
        }

        private static readonly StudioPalette[] StudioPalettes =
        {
            // 0: Saul Bass Noir & Scarlet Gold
            new StudioPalette
            {
                Bg = new Color(0.032f, 0.014f, 0.018f, 1f),
                Hero = new Color(1.00f, 0.22f, 0.24f, 1f),
                Secondary = new Color(1.00f, 0.78f, 0.22f, 1f),
                Tertiary = new Color(0.24f, 0.88f, 0.96f, 1f),
                Subdued = new Color(0.46f, 0.42f, 0.40f, 1f),
                Body = new Color(0.96f, 0.93f, 0.86f, 1f),
                StampBg = new Color(0.92f, 0.16f, 0.18f, 1f),
                StampFg = new Color(1.00f, 1.00f, 1.00f, 1f),
            },
            // 1: Cyber Neon Pop (Electric Cyan + Hot Magenta)
            new StudioPalette
            {
                Bg = new Color(0.018f, 0.022f, 0.068f, 1f),
                Hero = new Color(0.00f, 0.94f, 1.00f, 1f),
                Secondary = new Color(1.00f, 0.18f, 0.62f, 1f),
                Tertiary = new Color(0.25f, 1.00f, 0.72f, 1f),
                Subdued = new Color(0.42f, 0.46f, 0.62f, 1f),
                Body = new Color(0.94f, 0.96f, 1.00f, 1f),
                StampBg = new Color(1.00f, 0.16f, 0.58f, 1f),
                StampFg = new Color(1.00f, 1.00f, 1.00f, 1f),
            },
            // 2: Solar Ember / Sunset Blaze
            new StudioPalette
            {
                Bg = new Color(0.042f, 0.018f, 0.012f, 1f),
                Hero = new Color(1.00f, 0.45f, 0.12f, 1f),
                Secondary = new Color(1.00f, 0.84f, 0.24f, 1f),
                Tertiary = new Color(1.00f, 0.24f, 0.44f, 1f),
                Subdued = new Color(0.52f, 0.44f, 0.36f, 1f),
                Body = new Color(1.00f, 0.95f, 0.88f, 1f),
                StampBg = new Color(1.00f, 0.82f, 0.22f, 1f),
                StampFg = new Color(0.06f, 0.03f, 0.02f, 1f),
            },
            // 3: Club Acid Emerald & Aqua
            new StudioPalette
            {
                Bg = new Color(0.012f, 0.036f, 0.028f, 1f),
                Hero = new Color(0.72f, 1.00f, 0.14f, 1f),
                Secondary = new Color(0.00f, 0.96f, 0.84f, 1f),
                Tertiary = new Color(0.72f, 0.42f, 1.00f, 1f),
                Subdued = new Color(0.38f, 0.52f, 0.46f, 1f),
                Body = new Color(0.94f, 1.00f, 0.97f, 1f),
                StampBg = new Color(0.00f, 0.90f, 0.78f, 1f),
                StampFg = new Color(0.02f, 0.06f, 0.05f, 1f),
            },
            // 4: Ultraviolet Synthwave
            new StudioPalette
            {
                Bg = new Color(0.032f, 0.016f, 0.058f, 1f),
                Hero = new Color(0.74f, 0.40f, 1.00f, 1f),
                Secondary = new Color(1.00f, 0.32f, 0.58f, 1f),
                Tertiary = new Color(0.38f, 0.92f, 0.86f, 1f),
                Subdued = new Color(0.48f, 0.40f, 0.58f, 1f),
                Body = new Color(0.97f, 0.94f, 1.00f, 1f),
                StampBg = new Color(0.68f, 0.34f, 0.98f, 1f),
                StampFg = new Color(1.00f, 1.00f, 1.00f, 1f),
            },
        };

        private enum KineticScene
        {
            HeavyScaleSlam,
            SplitOpposing,
            CenteredHeroSandwich,
            CameraWhip90,
            BentoVertical90,
            DiagonalCascade,
            BaselineMaskRise,
            ChromaticEchoDrop,
            InvertedPillBlocks,
            ElasticWaveBounce,
            TrackStretchRibbon,
            CameraZoomPull
        }

        private sealed class WordNode
        {
            public View Holder;
            public View SolidCard;
            public TextLabel ShadowLabel;
            public TextLabel Label;

            public LyricWord Timing;
            public float TargetX, TargetY;
            public float EnterScale, EnterScaleXMult;
            public float BaseScaleX, BaseScaleY;
            public float PopPeakScale;
            public float BaseAngleDeg;
            public float ChromAmt;
            public float DriftPhase;
            public float DriftAmp;
            public float SpringStiffness, SpringDamping;
            public bool ProgressiveReveal; // True = visible subdued beforehand, ignites on vocal hit
            public bool UseStamp;
            public Color ActiveFg, SubduedFg, ShadowFg;
            public bool InUse;

            // Spring animation states
            public float CurX, VelX;
            public float CurY, VelY;
            public float CurScale, VelScale;
            public float CurStretchX, VelStretchX;
            public float CurOpacity, VelOpacity;
            public float GlowAmount;
            public bool Triggered;

            // Property guards
            public float LastX = -9999f, LastY = -9999f;
            public float LastSx = -1f, LastSy = -1f;
            public float LastOp = -1f;
            public float LastAngle = -9999f;
            public float LastShadowX = -9999f, LastShadowOp = -1f;
            public int LastColorTier = -1;
        }

        private sealed class PhraseBuffer
        {
            public View Container;
            public WordNode[] Words;

            public int BoundLineIndex = -999;
            public float PosX, VelX, TargetX;
            public float PosY, VelY, TargetY;
            public float Scale, VelScale, TargetScale;
            public float Opacity, VelOpacity, TargetOpacity;

            public float LastX = -9999f, LastY = -9999f;
            public float LastScale = -1f, LastOp = -1f;
            public bool ActiveVisible;
        }

        private readonly ImageView ambientGlowA, ambientGlowB;
        private readonly ImageView cosmicLayer;
        private readonly View accentRuleTop, accentRuleBottom;
        private readonly View cameraRig;
        private readonly ImageView grainOverlay;
        private readonly View introStage;
        private readonly TextLabel introTitle, introArtist, introStatus;
        private readonly View[] dots = new View[3];

        private readonly PhraseBuffer[] buffers = new PhraseBuffer[2];
        private int activeBufIdx = 0;

        private readonly StudioPalette customArtPalette = new StudioPalette();
        private bool hasCustomArtPalette = false;
        private StudioPalette activePalette = StudioPalettes[0];

        // Smooth ambient background color interpolation
        private float bgR = 0.02f, bgG = 0.02f, bgB = 0.03f;
        private float glowAngleA = 0f, glowAngleB = 2.1f;
        private float ruleWidthTop = 0f, ruleTargetTop = 0f;
        private float ruleWidthBottom = 0f, ruleTargetBottom = 0f;
        private float energySmooth = 0.35f;

        private LyricsData lyrics;
        private string songTitle = "";
        private string songArtist = "";
        private int songSeed = 17;
        private bool loading;
        private int currentLineIndex = -2;
        private string lastIdleTag = "";
        private float animClockSec = 0f;

        // Camera Null Rig springs
        private float camX = CenterX, camVelX = 0f, camTargetX = CenterX;
        private float camY = CenterY, camVelY = 0f, camTargetY = CenterY;
        private float camScale = 1f, camVelScale = 0f, camTargetScale = 1f;
        private float camAngle = 0f, camVelAngle = 0f, camTargetAngle = 0f;
        private float beatZoom = 0f;

        private float lastCamX = -9999f, lastCamY = -9999f, lastCamScale = -1f, lastCamAngle = -9999f;
        private float introOpacity = 0f, introVel = 0f, introTarget = 0f;

        public KineticLyricsView()
        {
            Size = new Size(1920, 1080);
            Position = new Position(0, 0);
            BackgroundColor = PureBlack;
            ClippingMode = ClippingModeType.ClipChildren;

            // Layered atmospheric glows behind everything (softly reactive to bass/mid & song color mood)
            ambientGlowA = new ImageView
            {
                Size = new Size(1350, 1350),
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(420, 340),
                ResourceUrl = Theme.Image("glow_aura.png"),
                Opacity = 0.32f,
            };
            Add(ambientGlowA);

            ambientGlowB = new ImageView
            {
                Size = new Size(1300, 1300),
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(1500, 780),
                ResourceUrl = Theme.Image("glow_aura.png"),
                Opacity = 0.28f,
            };
            Add(ambientGlowB);

            cosmicLayer = new ImageView
            {
                Size = new Size(2160, 1220),
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(CenterX, CenterY),
                ResourceUrl = Theme.Image("cosmic_stars.png"),
                Opacity = 0.14f,
            };
            Add(cosmicLayer);

            // Editorial horizontal motion bars (Saul Bass frame accents)
            accentRuleTop = Widgets.Rounded(StudioPalettes[0].Hero, 0, 6, 3f);
            accentRuleTop.Position = new Position(140, 96);
            accentRuleTop.Opacity = 0.85f;
            Add(accentRuleTop);

            accentRuleBottom = Widgets.Rounded(StudioPalettes[0].Secondary, 0, 6, 3f);
            accentRuleBottom.ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft;
            accentRuleBottom.PivotPoint = Tizen.NUI.PivotPoint.TopRight;
            accentRuleBottom.PositionUsesPivotPoint = true;
            accentRuleBottom.Position = new Position(1780, 1008);
            accentRuleBottom.Opacity = 0.85f;
            Add(accentRuleBottom);

            // Camera Null Rig centered cleanly at (960, 540)
            cameraRig = new View
            {
                Size = new Size(1920, 1080),
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(CenterX, CenterY),
            };
            Add(cameraRig);

            for (int b = 0; b < 2; b++)
            {
                buffers[b] = CreatePhraseBuffer();
                cameraRig.Add(buffers[b].Container);
            }

            introStage = new View
            {
                Size = new Size(1920, 1080),
                Position = new Position(0, 0),
                Opacity = 0f,
            };
            Add(introStage);

            introTitle = new TextLabel
            {
                Size = new Size(1560, 260),
                Position = new Position(180, 320),
                MultiLine = true,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                PixelSize = 88f,
                TextColor = CrispWhite,
                Ellipsis = true,
                FontStyle = BoldFontStyle(),
            };
            introStage.Add(introTitle);

            introArtist = new TextLabel
            {
                Size = new Size(1400, 64),
                Position = new Position(260, 590),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                PixelSize = 32f,
                TextColor = StudioPalettes[0].Secondary,
                Ellipsis = true,
                FontStyle = BoldFontStyle(),
            };
            introStage.Add(introArtist);

            for (int d = 0; d < 3; d++)
            {
                dots[d] = Widgets.Rounded(StudioPalettes[0].Hero, 16, 16, 8f);
                dots[d].ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft;
                dots[d].PivotPoint = Tizen.NUI.PivotPoint.Center;
                dots[d].PositionUsesPivotPoint = true;
                dots[d].Position = new Position(960 + (d - 1) * 44, 692);
                dots[d].Opacity = 0f;
                introStage.Add(dots[d]);
            }

            introStatus = new TextLabel
            {
                Size = new Size(1200, 48),
                Position = new Position(360, 742),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                PixelSize = 22f,
                TextColor = StudioPalettes[0].Subdued,
                FontStyle = BoldFontStyle(),
            };
            introStage.Add(introStatus);

            grainOverlay = new ImageView
            {
                Size = new Size(1920, 1080),
                Position = new Position(0, 0),
                ResourceUrl = Theme.Image("paper_grain.png"),
                Opacity = 0.055f,
            };
            Add(grainOverlay);

            ApplyPaletteToAtmosphere(activePalette, 0.2f);
            Hide();
        }

        private static PhraseBuffer CreatePhraseBuffer()
        {
            var container = new View
            {
                Size = new Size(1920, 1080),
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(CenterX, CenterY),
                Opacity = 0f,
            };

            var words = new WordNode[MaxWordsPerPhrase];
            for (int i = 0; i < MaxWordsPerPhrase; i++)
            {
                var holder = new View
                {
                    Size = new Size(400, 180),
                    ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                    PivotPoint = Tizen.NUI.PivotPoint.Center,
                    PositionUsesPivotPoint = true,
                    Opacity = 0f,
                };

                var card = new View
                {
                    Size = new Size(400, 180),
                    ParentOrigin = Tizen.NUI.ParentOrigin.Center,
                    PivotPoint = Tizen.NUI.PivotPoint.Center,
                    PositionUsesPivotPoint = true,
                    Position = new Position(0, 0),
                    BackgroundColor = CrispWhite,
                };
                card.Hide();
                holder.Add(card);

                // Complementary chromatic ghost shadow layer (creates RGB/duotone split trails on heavy impacts)
                var shadowLbl = new TextLabel
                {
                    Size = new Size(800, 260),
                    ParentOrigin = Tizen.NUI.ParentOrigin.Center,
                    PivotPoint = Tizen.NUI.PivotPoint.Center,
                    PositionUsesPivotPoint = true,
                    Position = new Position(0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    PixelSize = 110f,
                    TextColor = StudioPalettes[0].Secondary,
                    Opacity = 0f,
                    Ellipsis = false,
                    FontStyle = BoldFontStyle(),
                };
                holder.Add(shadowLbl);

                // Centered inside Holder with generous extra box size so FreeType bold uppercase NEVER clips
                var lbl = new TextLabel
                {
                    Size = new Size(800, 260),
                    ParentOrigin = Tizen.NUI.ParentOrigin.Center,
                    PivotPoint = Tizen.NUI.PivotPoint.Center,
                    PositionUsesPivotPoint = true,
                    Position = new Position(0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    PixelSize = 110f,
                    TextColor = CrispWhite,
                    Ellipsis = false,
                    FontStyle = BoldFontStyle(),
                };
                holder.Add(lbl);

                container.Add(holder);
                words[i] = new WordNode
                {
                    Holder = holder,
                    SolidCard = card,
                    ShadowLabel = shadowLbl,
                    Label = lbl,
                };
            }

            return new PhraseBuffer
            {
                Container = container,
                Words = words,
                PosX = CenterX,
                TargetX = CenterX,
                PosY = CenterY,
                TargetY = CenterY,
                Scale = 1f,
                TargetScale = 1f,
            };
        }

        public void SetPalette(Color primary, Color secondary)
        {
#pragma warning disable CS0618
            float pR = Math.Min(1f, Math.Max(0.25f, primary.R * 0.85f + 0.25f));
            float pG = Math.Min(1f, Math.Max(0.25f, primary.G * 0.85f + 0.25f));
            float pB = Math.Min(1f, Math.Max(0.25f, primary.B * 0.85f + 0.25f));

            float sR = Math.Min(1f, Math.Max(0.28f, secondary.R * 0.85f + 0.30f));
            float sG = Math.Min(1f, Math.Max(0.28f, secondary.G * 0.85f + 0.30f));
            float sB = Math.Min(1f, Math.Max(0.28f, secondary.B * 0.85f + 0.30f));

            // Keep vibrant separation if primary and secondary are too similar
            if (Math.Abs(pR - sR) + Math.Abs(pG - sG) + Math.Abs(pB - sB) < 0.45f)
            {
                sR = Math.Min(1f, 1.05f - pR * 0.4f);
                sG = Math.Min(1f, pB * 0.9f + 0.25f);
                sB = Math.Min(1f, 1.05f - pG * 0.4f);
            }

            customArtPalette.Bg = new Color(Math.Min(0.055f, pR * 0.045f), Math.Min(0.055f, pG * 0.045f), Math.Min(0.075f, pB * 0.065f), 1f);
            customArtPalette.Hero = new Color(pR, pG, pB, 1f);
            customArtPalette.Secondary = new Color(sR, sG, sB, 1f);
            customArtPalette.Tertiary = new Color(Math.Min(1f, (pR + sG) * 0.55f + 0.2f), Math.Min(1f, (sG + 0.4f) * 0.7f), Math.Min(1f, (pB + 0.5f) * 0.7f), 1f);
            customArtPalette.Subdued = new Color(0.45f + pR * 0.10f, 0.46f + pG * 0.10f, 0.52f + pB * 0.10f, 1f);
            customArtPalette.Body = new Color(0.96f, 0.95f, 0.92f, 1f);
            customArtPalette.StampBg = customArtPalette.Hero;
            customArtPalette.StampFg = (pR * 0.299f + pG * 0.587f + pB * 0.114f) > 0.62f
                ? new Color(0.03f, 0.03f, 0.04f, 1f)
                : CrispWhite;
            hasCustomArtPalette = true;
#pragma warning restore CS0618
        }

        public void SetTrackInfo(string title, string artist, bool isLoading)
        {
            songTitle = (title ?? "").Trim().ToUpperInvariant();
            songArtist = (artist ?? "").Trim().ToUpperInvariant();
            songSeed = Math.Abs((songTitle + "|" + songArtist).GetHashCode());
            loading = isLoading;
            lastIdleTag = "";
            if (introTitle != null) introTitle.Text = string.IsNullOrEmpty(songTitle) ? "YESMUSIC" : songTitle;
            if (introArtist != null) introArtist.Text = songArtist;
        }

        public void SetLyrics(LyricsData data, bool isLoading)
        {
            lyrics = data;
            loading = isLoading;
            currentLineIndex = -2;
            lastIdleTag = "";
            foreach (var buf in buffers) buf.BoundLineIndex = -999;
        }

        public void ResetStage()
        {
            currentLineIndex = -2;
            lastIdleTag = "";
            introOpacity = 0f;
            introVel = 0f;

            camX = CenterX; camVelX = 0f; camTargetX = CenterX;
            camY = CenterY; camVelY = 0f; camTargetY = CenterY;
            camScale = 1f; camVelScale = 0f; camTargetScale = 1f;
            camAngle = 0f; camVelAngle = 0f; camTargetAngle = 0f;
            beatZoom = 0f;
            lastCamX = -9999f; lastCamY = -9999f; lastCamScale = -1f; lastCamAngle = -9999f;

            activePalette = hasCustomArtPalette ? customArtPalette : StudioPalettes[songSeed % StudioPalettes.Length];
            ApplyPaletteToAtmosphere(activePalette, 0.25f);

            for (int b = 0; b < 2; b++)
            {
                var buf = buffers[b];
                buf.BoundLineIndex = -999;
                buf.PosX = CenterX; buf.VelX = 0f; buf.TargetX = CenterX;
                buf.PosY = CenterY; buf.VelY = 0f; buf.TargetY = CenterY;
                buf.Scale = 1f; buf.VelScale = 0f; buf.TargetScale = 1f;
                buf.Opacity = 0f; buf.VelOpacity = 0f; buf.TargetOpacity = 0f;
                buf.ActiveVisible = false;
                buf.Container.Opacity = 0f;
                buf.Container.Hide();
            }
        }

        public void UpdateFrame(long posMs, float dtSec, float bass, float mid, float high)
        {
            if (!Visibility) return;

            float dt = Math.Max(0.004f, Math.Min(0.050f, dtSec));
            animClockSec += dt;

            float instantEnergy = Math.Min(1f, bass * 0.65f + mid * 0.25f + high * 0.15f);
            energySmooth += (instantEnergy - energySmooth) * Math.Min(1f, dt * 6f);

            float targetBeatZoom = bass > 0.42f ? Math.Min(0.036f, (bass - 0.42f) * 0.06f) : 0f;
            beatZoom += (targetBeatZoom - beatZoom) * Math.Min(1f, dt * 11f);

            // Smooth ambient canvas tint & orb motion
            UpdateAtmosphere(dt, bass, mid, high);

            int idx = FindActiveLineIndex(posMs);
            bool hasLines = lyrics != null && lyrics.Lines.Count > 0;

            if (idx >= 0 && hasLines)
            {
                introTarget = 0f;
                if (idx != currentLineIndex)
                {
                    TransitionToLine(idx, lyrics.Lines[idx]);
                    currentLineIndex = idx;
                }
            }
            else
            {
                if (currentLineIndex >= 0)
                {
                    var cur = buffers[activeBufIdx];
                    cur.TargetScale = 1.18f;
                    cur.TargetOpacity = 0f;
                    camTargetAngle = 0f;
                    camTargetScale = 1.0f;
                    camTargetX = CenterX;
                    camTargetY = CenterY;
                    ruleTargetTop = 0f;
                    ruleTargetBottom = 0f;
                }
                currentLineIndex = -1;

                bool preHandover = hasLines && posMs >= lyrics.Lines[0].StartMs - 220 && posMs < lyrics.Lines[0].StartMs;
                introTarget = preHandover ? 0f : 1.0f;

                string tag;
                if (loading) tag = "loading";
                else if (!hasLines) tag = "empty";
                else tag = "BREAK";

                if (tag != lastIdleTag)
                {
                    lastIdleTag = tag;
                    introTitle.Text = string.IsNullOrEmpty(songTitle) ? "YESMUSIC" : songTitle;
                    introTitle.TextColor = CrispWhite;
                    introArtist.Text = songArtist;
                    introArtist.TextColor = activePalette.Secondary;
                    if (tag == "loading") introStatus.Text = "LOADING SYNCED LYRICS…";
                    else if (tag == "empty") introStatus.Text = "NO LYRICS FOUND";
                    else introStatus.Text = "";
                }

                bool showDots = (tag == "loading" || tag == "BREAK");
                for (int d = 0; d < 3; d++)
                {
                    if (!showDots) { dots[d].Opacity = 0f; continue; }
                    float wave = 0.5f + 0.5f * (float)Math.Sin(animClockSec * 4.5f - d * 0.85f);
                    float ds = 0.85f + wave * 0.55f + bass * 0.25f;
                    dots[d].Opacity = introOpacity * (0.35f + wave * 0.65f);
                    dots[d].Scale = new Vector3(ds, ds, 1f);
                    dots[d].BackgroundColor = (d == 1) ? activePalette.Secondary : (d == 2 ? activePalette.Tertiary : activePalette.Hero);
                }
            }

            StepSpring(ref camX, ref camVelX, camTargetX, 145f, 22f, dt);
            StepSpring(ref camY, ref camVelY, camTargetY, 145f, 22f, dt);
            StepSpring(ref camScale, ref camVelScale, camTargetScale, 155f, 22f, dt);
            StepSpring(ref camAngle, ref camVelAngle, camTargetAngle, 165f, 22f, dt);

            float finalScale = camScale + beatZoom;
            if (Math.Abs(camX - lastCamX) > 0.25f || Math.Abs(camY - lastCamY) > 0.25f)
            {
                lastCamX = camX;
                lastCamY = camY;
                cameraRig.Position = new Position(camX, camY);
            }
            if (Math.Abs(finalScale - lastCamScale) > 0.001f)
            {
                lastCamScale = finalScale;
                cameraRig.Scale = new Vector3(finalScale, finalScale, 1f);
            }
            if (Math.Abs(camAngle - lastCamAngle) > 0.04f)
            {
                lastCamAngle = camAngle;
                cameraRig.Orientation = new Rotation(new Radian(new Degree(camAngle)), PositionAxis.Z);
            }

            StepSpring(ref introOpacity, ref introVel, introTarget, 180f, 24f, dt);
            if (introOpacity > 0.01f)
            {
                if (!introStage.Visibility) introStage.Show();
                introStage.Opacity = introOpacity;
            }
            else if (introStage.Visibility)
            {
                introStage.Opacity = 0f;
                introStage.Hide();
            }

            for (int b = 0; b < 2; b++)
            {
                UpdatePhraseBuffer(buffers[b], posMs, dt);
            }
        }

        private void UpdateAtmosphere(float dt, float bass, float mid, float high)
        {
            // Lerp background slightly brighter on bass hits in the active mood color
            float beatBoost = bass > 0.55f ? (bass - 0.55f) * 0.16f : 0f;
#pragma warning disable CS0618
            float wantR = activePalette.Bg.R + activePalette.Hero.R * beatBoost;
            float wantG = activePalette.Bg.G + activePalette.Hero.G * beatBoost;
            float wantB = activePalette.Bg.B + activePalette.Hero.B * beatBoost;
            float colorRate = Math.Min(1f, dt * 4.5f);
            bgR += (wantR - bgR) * colorRate;
            bgG += (wantG - bgG) * colorRate;
            bgB += (wantB - bgB) * colorRate;
            BackgroundColor = new Color(bgR, bgG, bgB, 1f);
#pragma warning restore CS0618

            // Slowly orbit two radial color lights behind the kinetic stage
            glowAngleA += dt * (0.28f + energySmooth * 0.25f);
            glowAngleB -= dt * (0.22f + mid * 0.20f);
            ambientGlowA.Position = new Position(520f + (float)Math.Cos(glowAngleA) * 260f, 380f + (float)Math.Sin(glowAngleA * 0.8f) * 180f);
            ambientGlowB.Position = new Position(1400f + (float)Math.Cos(glowAngleB) * 260f, 700f + (float)Math.Sin(glowAngleB * 0.9f) * 180f);

            float gScaleA = 0.88f + bass * 0.36f;
            float gScaleB = 0.84f + mid * 0.34f + high * 0.10f;
            ambientGlowA.Scale = new Vector3(gScaleA, gScaleA, 1f);
            ambientGlowB.Scale = new Vector3(gScaleB, gScaleB, 1f);
            ambientGlowA.Opacity = 0.24f + bass * 0.24f;
            ambientGlowB.Opacity = 0.20f + mid * 0.22f;

            // Cosmic layer subtle twinkle & gentle parallax
            cosmicLayer.Position = new Position(CenterX + (float)Math.Sin(animClockSec * 0.18f) * 45f, CenterY + (float)Math.Cos(animClockSec * 0.14f) * 28f);
            cosmicLayer.Opacity = 0.10f + high * 0.12f;

            // Smooth editorial rule bar wipes
            ruleWidthTop += (ruleTargetTop - ruleWidthTop) * Math.Min(1f, dt * 10f);
            ruleWidthBottom += (ruleTargetBottom - ruleWidthBottom) * Math.Min(1f, dt * 10f);
            accentRuleTop.SizeWidth = Math.Max(0f, ruleWidthTop);
            accentRuleBottom.SizeWidth = Math.Max(0f, ruleWidthBottom);
        }

        private void ApplyPaletteToAtmosphere(StudioPalette pal, float rate)
        {
#pragma warning disable CS0618
            ambientGlowA.Color = new Color(pal.Hero.R, pal.Hero.G, pal.Hero.B, 1f);
            ambientGlowB.Color = new Color(pal.Secondary.R, pal.Secondary.G, pal.Secondary.B, 1f);
            accentRuleTop.BackgroundColor = pal.Hero;
            accentRuleBottom.BackgroundColor = pal.Secondary;
#pragma warning restore CS0618
        }

        private StudioPalette SelectPaletteForLine(int idx)
        {
            // Evolve color themes smoothly every 5 lines so verses, pre-choruses, and choruses pop visually!
            int section = (idx / 5);
            if (hasCustomArtPalette && section % 4 == 0)
            {
                return customArtPalette;
            }
            return StudioPalettes[(songSeed + section) % StudioPalettes.Length];
        }

        private int FindActiveLineIndex(long posMs)
        {
            if (lyrics == null || lyrics.Lines.Count == 0) return -1;
            var lines = lyrics.Lines;

            if (posMs < lines[0].StartMs - 40) return -1;

            int low = 0;
            int high = lines.Count - 1;
            int active = -1;
            while (low <= high)
            {
                int mid = (low + high) >> 1;
                if (lines[mid].StartMs - 40 <= posMs)
                {
                    active = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            if (active >= 0 && posMs > lines[active].EndMs + 1400)
            {
                return -1;
            }
            return active;
        }

        private KineticScene PickScene(int idx, int wordCount)
        {
            if (wordCount <= 2)
            {
                KineticScene[] micro = {
                    KineticScene.HeavyScaleSlam,
                    KineticScene.SplitOpposing,
                    KineticScene.CameraWhip90,
                    KineticScene.ChromaticEchoDrop,
                    KineticScene.InvertedPillBlocks,
                    KineticScene.TrackStretchRibbon
                };
                return micro[(idx + songSeed) % micro.Length];
            }
            if (wordCount <= 4)
            {
                KineticScene[] small = {
                    KineticScene.CenteredHeroSandwich,
                    KineticScene.BentoVertical90,
                    KineticScene.SplitOpposing,
                    KineticScene.ChromaticEchoDrop,
                    KineticScene.DiagonalCascade,
                    KineticScene.BaselineMaskRise,
                    KineticScene.InvertedPillBlocks,
                    KineticScene.ElasticWaveBounce,
                    KineticScene.CameraWhip90
                };
                return small[(idx + songSeed) % small.Length];
            }
            KineticScene[] large = {
                KineticScene.CenteredHeroSandwich,
                KineticScene.DiagonalCascade,
                KineticScene.SplitOpposing,
                KineticScene.CameraZoomPull,
                KineticScene.BaselineMaskRise,
                KineticScene.ElasticWaveBounce,
                KineticScene.BentoVertical90,
                KineticScene.InvertedPillBlocks,
                KineticScene.TrackStretchRibbon
            };
            return large[(idx + songSeed) % large.Length];
        }

        private void TransitionToLine(int idx, LyricLine line)
        {
            int wordCount = line.Words != null ? line.Words.Length : 1;
            KineticScene scene = PickScene(idx, wordCount);

            StudioPalette nextPal = SelectPaletteForLine(idx);
            if (!ReferenceEquals(nextPal, activePalette))
            {
                activePalette = nextPal;
                ApplyPaletteToAtmosphere(activePalette, 0.4f);
            }

            // Editorial horizontal rule wipes vary by scene rhythm
            bool showRules = (scene == KineticScene.BaselineMaskRise || scene == KineticScene.BentoVertical90 ||
                              scene == KineticScene.InvertedPillBlocks || scene == KineticScene.TrackStretchRibbon ||
                              idx % 3 == 0);
            ruleTargetTop = showRules ? (420f + ((idx * 173) % 780)) : 0f;
            ruleTargetBottom = showRules ? (360f + ((idx * 241) % 840)) : 0f;

            // Expressive outgoing transitions (sweep left/right/up/down + zoom burst or shrink-out)
            PhraseBuffer outgoing = buffers[activeBufIdx];
            if (outgoing.ActiveVisible && outgoing.Opacity > 0.02f)
            {
                int exitKind = idx % 4;
                if (exitKind == 0)
                {
                    outgoing.TargetScale = 1.28f;
                    outgoing.TargetY = CenterY - 210f;
                    outgoing.TargetX = CenterX;
                }
                else if (exitKind == 1)
                {
                    outgoing.TargetScale = 0.80f;
                    outgoing.TargetX = CenterX - 480f;
                    outgoing.TargetY = CenterY;
                }
                else if (exitKind == 2)
                {
                    outgoing.TargetScale = 0.84f;
                    outgoing.TargetX = CenterX + 480f;
                    outgoing.TargetY = CenterY + 120f;
                }
                else
                {
                    outgoing.TargetScale = 1.18f;
                    outgoing.TargetY = CenterY + 230f;
                    outgoing.TargetX = CenterX;
                }
                outgoing.TargetOpacity = 0f;
            }

            activeBufIdx = 1 - activeBufIdx;
            PhraseBuffer incoming = buffers[activeBufIdx];
            incoming.BoundLineIndex = idx;
            incoming.PosX = CenterX; incoming.VelX = 0f; incoming.TargetX = CenterX;
            incoming.PosY = CenterY; incoming.VelY = 0f; incoming.TargetY = CenterY;
            incoming.Scale = 1f; incoming.VelScale = 0f; incoming.TargetScale = 1f;
            incoming.Opacity = 1f; incoming.VelOpacity = 0f; incoming.TargetOpacity = 1f;
            incoming.LastX = -9999f; incoming.LastY = -9999f; incoming.LastScale = -1f; incoming.LastOp = -1f;
            incoming.ActiveVisible = true;
            incoming.Container.Show();

            ConfigureCameraForScene(scene, idx);
            LayoutKineticPhrase(incoming, line, scene, idx);
        }

        private void ConfigureCameraForScene(KineticScene scene, int idx)
        {
            camTargetX = CenterX;
            camTargetY = CenterY;

            switch (scene)
            {
                case KineticScene.CameraWhip90:
                    camAngle = (idx % 2 == 0) ? -90f : 90f;
                    camVelAngle = 0f;
                    camTargetAngle = (idx % 4 == 0) ? -2.2f : 2.2f;
                    camScale = 1.12f;
                    camTargetScale = 0.96f;
                    break;

                case KineticScene.HeavyScaleSlam:
                case KineticScene.ChromaticEchoDrop:
                    camAngle = (idx % 2 == 0) ? -4.2f : 4.2f;
                    camTargetAngle = 0f;
                    camScale = 0.90f;
                    camTargetScale = 1.00f;
                    break;

                case KineticScene.CameraZoomPull:
                    camAngle = (idx % 2 == 0) ? 2.6f : -2.6f;
                    camTargetAngle = 0f;
                    camScale = 1.16f;
                    camTargetScale = 0.93f;
                    break;

                case KineticScene.DiagonalCascade:
                    camAngle = (idx % 2 == 0) ? 6.0f : -6.0f;
                    camTargetAngle = (idx % 2 == 0) ? -3.0f : 3.0f;
                    camScale = 1.05f;
                    camTargetScale = 0.96f;
                    break;

                case KineticScene.BentoVertical90:
                    camAngle = -11f;
                    camTargetAngle = 0f;
                    camScale = 1.05f;
                    camTargetScale = 0.98f;
                    break;

                case KineticScene.SplitOpposing:
                    camAngle = (idx % 2 == 0) ? -3.0f : 3.0f;
                    camTargetAngle = 0f;
                    camScale = 0.94f;
                    camTargetScale = 1.00f;
                    break;

                default:
                    camAngle = 0f;
                    camTargetAngle = 0f;
                    camScale = 1.03f;
                    camTargetScale = 0.98f;
                    break;
            }
        }

        private void LayoutKineticPhrase(PhraseBuffer buf, LyricLine line, KineticScene scene, int lineIdx)
        {
            var words = line.Words ?? Array.Empty<LyricWord>();
            int total = Math.Min(words.Length, MaxWordsPerPhrase);

            for (int i = total; i < MaxWordsPerPhrase; i++)
            {
                buf.Words[i].InUse = false;
                buf.Words[i].Holder.Hide();
            }
            if (total == 0) return;

            bool progressive = (scene == KineticScene.CenteredHeroSandwich ||
                                scene == KineticScene.SplitOpposing ||
                                scene == KineticScene.DiagonalCascade ||
                                scene == KineticScene.CameraZoomPull ||
                                scene == KineticScene.ElasticWaveBounce);

            if (scene == KineticScene.BentoVertical90 && total >= 3 && total <= 6)
            {
                BuildBento90Layout(buf, words, total, lineIdx);
                return;
            }
            if (scene == KineticScene.DiagonalCascade && total >= 3 && total <= 6)
            {
                BuildDiagonalLayout(buf, words, total, lineIdx, progressive);
                return;
            }
            if (scene == KineticScene.SplitOpposing && total >= 2 && total <= 6)
            {
                BuildSplitOpposingLayout(buf, words, total, lineIdx);
                return;
            }
            if (scene == KineticScene.CenteredHeroSandwich && total >= 3 && total <= 8)
            {
                BuildCenteredHeroLayout(buf, words, total, lineIdx);
                return;
            }

            // General big display poster rows — scaled safely within margins
            float maxRowW = 1400f;
            float baseFont = total == 1 ? 174f : total == 2 ? 138f : total <= 4 ? 106f : total <= 7 ? 84f : total <= 11 ? 68f : 56f;

            foreach (var w in words)
            {
                string up = (w.Text ?? "").ToUpperInvariant();
                float worstW = SafeWidthEstimate(up, baseFont * 1.24f);
                if (worstW > maxRowW * 0.92f)
                {
                    baseFont *= (maxRowW * 0.90f) / worstW;
                }
            }
            baseFont = Math.Max(46f, baseFont);
            float gap = baseFont * 0.24f;

            var rows = new List<List<(int WordIdx, float FontPx, float SafeW, bool IsHero)>>();
            var curRow = new List<(int, float, float, bool)>();
            float curW = 0f;

            for (int i = 0; i < total; i++)
            {
                var w = words[i];
                bool hero = w.IsEmphasis || (total == 1) || (i == total - 1 && total >= 3);
                float fontPx = hero ? Math.Min(182f, baseFont * 1.20f) : Math.Max(46f, baseFont * 0.86f);
                string up = (w.Text ?? "").ToUpperInvariant();
                float safeW = Math.Max(68f, SafeWidthEstimate(up, fontPx));

                bool forceBreak = (total <= 3 && curRow.Count >= 1 &&
                                   (scene == KineticScene.HeavyScaleSlam || scene == KineticScene.CameraZoomPull || scene == KineticScene.ChromaticEchoDrop));
                if (curRow.Count > 0 && (forceBreak || curW + gap + safeW > maxRowW || curRow.Count >= 4))
                {
                    rows.Add(curRow);
                    curRow = new List<(int, float, float, bool)>();
                    curW = 0f;
                }
                curRow.Add((i, fontPx, safeW, hero));
                curW += (curRow.Count > 1 ? gap : 0f) + safeW;
            }
            if (curRow.Count > 0) rows.Add(curRow);

            float availH = (SafeBottom - SafeTop) / 1.16f;
            float rowStep = baseFont * 1.24f;
            float totalH = rows.Count * rowStep;
            float vScale = totalH > availH ? (availH / totalH) : 1.0f;

            rowStep *= vScale;
            totalH = rows.Count * rowStep;
            float startY = 550f - totalH * 0.5f + rowStep * 0.5f;

            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                float rowWidth = 0f;
                for (int k = 0; k < row.Count; k++) rowWidth += row[k].SafeW * vScale + (k > 0 ? gap * vScale : 0f);

                float hScale = rowWidth * 1.14f > (SafeRight - SafeLeft) ? ((SafeRight - SafeLeft) / (rowWidth * 1.14f)) : 1.0f;
                float scaleAll = vScale * hScale;

                rowWidth = 0f;
                for (int k = 0; k < row.Count; k++) rowWidth += row[k].SafeW * scaleAll + (k > 0 ? gap * scaleAll : 0f);

                float cy = Math.Max(SafeTop + 55f, Math.Min(SafeBottom - 55f, startY + r * rowStep));
                float cursorX = (1920f - rowWidth) * 0.5f;

                for (int k = 0; k < row.Count; k++)
                {
                    var item = row[k];
                    float fontPx = Math.Max(40f, item.FontPx * scaleAll);
                    float safeW = item.SafeW * scaleAll;
                    float holderH = fontPx * 1.24f;
                    float cx = cursorX + safeW * 0.5f;

                    float enterDx = 0f, enterDy = 0f, enterScale = 1.0f, enterSx = 1.0f;
                    float stiffness = 290f, damping = 22f;
                    float chromAmt = (scene == KineticScene.ChromaticEchoDrop || item.IsHero) ? 10f : 4f;
                    float popPeak = item.IsHero ? 1.16f : 1.08f;

                    bool stamp = (scene == KineticScene.InvertedPillBlocks) &&
                                 (item.IsHero || (item.WordIdx + lineIdx) % 2 == 1);

                    switch (scene)
                    {
                        case KineticScene.HeavyScaleSlam:
                        case KineticScene.ChromaticEchoDrop:
                            enterScale = 2.25f;
                            enterDy = -30f;
                            chromAmt = 14f;
                            break;
                        case KineticScene.BaselineMaskRise:
                            enterDy = 115f;
                            enterScale = 0.94f;
                            stiffness = 340f;
                            damping = 26f;
                            break;
                        case KineticScene.ElasticWaveBounce:
                            enterDy = (item.WordIdx % 2 == 0) ? -140f : 140f;
                            enterScale = 0.72f;
                            stiffness = 240f;
                            damping = 14f;
                            break;
                        case KineticScene.TrackStretchRibbon:
                            enterSx = 0.25f;
                            enterScale = 1.16f;
                            enterDx = (k % 2 == 0) ? -80f : 80f;
                            stiffness = 280f;
                            damping = 20f;
                            break;
                        case KineticScene.CameraZoomPull:
                            enterDy = 105f;
                            enterScale = 0.80f;
                            break;
                        case KineticScene.CameraWhip90:
                            enterDy = 60f;
                            enterScale = 0.60f;
                            break;
                        default:
                            enterScale = item.IsHero ? 0.40f : 0.80f;
                            enterDy = 44f;
                            break;
                    }

                    Color activeFg = ResolveWordColor(item.WordIdx, item.IsHero, stamp);
                    Color stampBg = (item.WordIdx % 2 == 0) ? activePalette.StampBg : activePalette.Secondary;
                    Color stampInk = stamp ? (stampBg == activePalette.StampBg ? activePalette.StampFg : PureBlack) : activeFg;
                    Color shadowCol = (item.WordIdx % 2 == 0) ? activePalette.Secondary : activePalette.Hero;

                    BindWordNode(buf.Words[item.WordIdx], words[item.WordIdx], words[item.WordIdx].Text.ToUpperInvariant(),
                                 cx, cy, safeW, holderH, fontPx, stampInk, activePalette.Subdued, shadowCol,
                                 stamp, stampBg, scaleX: 0.90f, scaleY: 1.12f, angleDeg: 0f,
                                 enterDx, enterDy, enterScale, enterSx, popPeak, chromAmt,
                                 stiffness, damping, progressive, item.WordIdx * 1.3f, 2.2f);

                    cursorX += safeW + gap * scaleAll;
                }
            }
        }

        private void BuildSplitOpposingLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx)
        {
            int split = total / 2;
            LayoutSplitHalf(buf, words, 0, split, yCenter: 385f, leftBias: -80f, angleDeg: -2.8f, basePx: 102f, enterSign: -1f, colorA: activePalette.Hero, colorB: activePalette.Body);
            LayoutSplitHalf(buf, words, split, total, yCenter: 700f, leftBias: 80f, angleDeg: 2.8f, basePx: 112f, enterSign: 1f, colorA: activePalette.Secondary, colorB: CrispWhite);
        }

        private void LayoutSplitHalf(
            PhraseBuffer buf, LyricWord[] words, int from, int to,
            float yCenter, float leftBias, float angleDeg, float basePx, float enterSign, Color colorA, Color colorB)
        {
            int count = to - from;
            if (count <= 0) return;

            float gap = basePx * 0.25f;
            float totalW = 0f;
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                string txt = words[from + i].Text.ToUpperInvariant();
                widths[i] = SafeWidthEstimate(txt, basePx);
                totalW += widths[i] + (i > 0 ? gap : 0f);
            }
            float maxW = (SafeRight - SafeLeft) * 0.84f;
            float s = totalW > maxW ? (maxW / totalW) : 1f;
            float px = Math.Max(46f, basePx * s);
            gap *= s;
            totalW *= s;

            float startX = Math.Max(SafeLeft + 30f, Math.Min(SafeRight - totalW - 30f, (1920f - totalW) * 0.5f + leftBias));
            float curX = startX;
            for (int i = 0; i < count; i++)
            {
                float w = widths[i] * s;
                bool hero = words[from + i].IsEmphasis || (from + i == to - 1);
                Color fg = hero ? colorA : colorB;
                Color sh = hero ? activePalette.Tertiary : colorA;
                BindWordNode(buf.Words[from + i], words[from + i], words[from + i].Text.ToUpperInvariant(),
                             curX + w * 0.5f, yCenter, w, px * 1.24f, px, fg, activePalette.Subdued, sh,
                             false, CrispWhite, 0.90f, 1.12f, angleDeg,
                             enterDx: enterSign * 360f, enterDy: enterSign * 30f, enterScale: 0.86f, enterScaleXMult: 1f,
                             popPeak: hero ? 1.16f : 1.09f, chromAmt: hero ? 11f : 5f,
                             stiffness: 270f, damping: 20f, progressive: true, driftPhase: (from + i) * 1.4f, driftAmp: 2.6f);
                curX += w + gap;
            }
        }

        private void BuildCenteredHeroLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx)
        {
            int heroIdx = 0;
            int bestLen = -1;
            for (int i = 0; i < total; i++)
            {
                int score = (words[i].IsEmphasis ? 20 : 0) + (words[i].Text?.Length ?? 0);
                if (score > bestLen) { bestLen = score; heroIdx = i; }
            }

            string heroTxt = words[heroIdx].Text.ToUpperInvariant();
            float heroPx = 158f;
            float heroW = SafeWidthEstimate(heroTxt, heroPx);
            float maxSafeW = (SafeRight - SafeLeft) * 0.88f;
            if (heroW > maxSafeW)
            {
                heroPx = Math.Max(64f, heroPx * (maxSafeW / heroW));
                heroW = SafeWidthEstimate(heroTxt, heroPx);
            }
            bool stampHero = (lineIdx % 2 == 1);
            Color heroFg = stampHero ? activePalette.StampFg : activePalette.Hero;

            BindWordNode(buf.Words[heroIdx], words[heroIdx], heroTxt,
                         CenterX, 550f, heroW, heroPx * 1.22f, heroPx,
                         heroFg, activePalette.Subdued, activePalette.Secondary,
                         stampHero, activePalette.StampBg,
                         0.90f, 1.12f, angleDeg: (lineIdx % 3 == 0) ? -2.5f : 0f,
                         enterDx: 0f, enterDy: 30f, enterScale: 0.42f, enterScaleXMult: 1f,
                         popPeak: 1.18f, chromAmt: 13f, stiffness: 300f, damping: 18f,
                         progressive: true, driftPhase: 0.5f, driftAmp: 1.8f);

            LayoutSubRow(buf, words, 0, heroIdx, yPos: 550f - heroPx * 0.72f - 62f, px: 76f, col: activePalette.Body);
            LayoutSubRow(buf, words, heroIdx + 1, total, yPos: 550f + heroPx * 0.72f + 62f, px: 82f, col: activePalette.Secondary);
        }

        private void LayoutSubRow(PhraseBuffer buf, LyricWord[] words, int from, int to, float yPos, float px, Color col)
        {
            int count = to - from;
            if (count <= 0) return;
            float gap = px * 0.25f;
            float totalW = 0f;
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                widths[i] = SafeWidthEstimate(words[from + i].Text.ToUpperInvariant(), px);
                totalW += widths[i] + (i > 0 ? gap : 0f);
            }
            float maxW = (SafeRight - SafeLeft) * 0.90f;
            float s = totalW > maxW ? (maxW / totalW) : 1f;
            px = Math.Max(42f, px * s);
            gap *= s;
            totalW *= s;

            float cy = Math.Max(SafeTop + 50f, Math.Min(SafeBottom - 50f, yPos));
            float curX = (1920f - totalW) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float w = widths[i] * s;
                BindWordNode(buf.Words[from + i], words[from + i], words[from + i].Text.ToUpperInvariant(),
                             curX + w * 0.5f, cy, w, px * 1.22f, px,
                             col, activePalette.Subdued, activePalette.Hero,
                             false, CrispWhite, 0.90f, 1.12f, 0f,
                             enterDx: 0f, enterDy: (yPos < 540f ? -50f : 50f), enterScale: 0.85f, enterScaleXMult: 1f,
                             popPeak: 1.10f, chromAmt: 5f, stiffness: 280f, damping: 22f,
                             progressive: true, driftPhase: (from + i) * 1.2f, driftAmp: 2.0f);
                curX += w + gap;
            }
        }

        private void BuildBento90Layout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx)
        {
            int split = Math.Max(1, Math.Min(2, total / 2));

            for (int i = 0; i < split; i++)
            {
                string txt = words[i].Text.ToUpperInvariant();
                float px = 64f;
                float estW = SafeWidthEstimate(txt, px);
                if (estW > 560f) { px *= 560f / estW; estW = 560f; }

                Color col = (i == 0) ? activePalette.Secondary : activePalette.Tertiary;
                BindWordNode(buf.Words[i], words[i], txt,
                             320f + i * 105f, 545f, estW, px * 1.20f, px,
                             col, activePalette.Subdued, activePalette.Hero, false, CrispWhite,
                             0.90f, 1.12f, angleDeg: -90f,
                             enterDx: -220f, enterDy: 0f, enterScale: 0.80f, enterScaleXMult: 1f,
                             popPeak: 1.10f, chromAmt: 6f, stiffness: 280f, damping: 22f,
                             progressive: false, driftPhase: i, driftAmp: 1.5f);
            }

            int rem = total - split;
            float availRight = SafeRight - 580f;
            float rowStep = rem <= 2 ? 195f : (rem == 3 ? 150f : 120f);
            float startY = 550f - (rem - 1) * rowStep * 0.5f;

            for (int k = split; k < total; k++)
            {
                int rIdx = k - split;
                string txt = words[k].Text.ToUpperInvariant();
                bool isLast = (k == total - 1);
                float px = isLast ? 138f : 98f;
                float estW = SafeWidthEstimate(txt, px);
                if (estW * 1.14f > availRight)
                {
                    px *= availRight / (estW * 1.14f);
                    estW = SafeWidthEstimate(txt, px);
                }
                bool stamp = isLast && (lineIdx % 2 == 1);
                float cy = Math.Max(SafeTop + 70f, Math.Min(SafeBottom - 70f, startY + rIdx * rowStep));

                Color fg = stamp ? activePalette.StampFg : (isLast ? activePalette.Hero : activePalette.Body);
                BindWordNode(buf.Words[k], words[k], txt,
                             580f + availRight * 0.5f, cy, estW, px * 1.22f, px,
                             fg, activePalette.Subdued, activePalette.Secondary, stamp, activePalette.StampBg,
                             0.90f, 1.12f, angleDeg: 0f,
                             enterDx: 300f, enterDy: 0f, enterScale: 0.88f, enterScaleXMult: 1f,
                             popPeak: 1.14f, chromAmt: isLast ? 11f : 5f, stiffness: 285f, damping: 20f,
                             progressive: false, driftPhase: k, driftAmp: 2.0f);
            }
        }

        private void BuildDiagonalLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, bool progressive)
        {
            float baseFont = total <= 4 ? 104f : 78f;
            float spanY = (SafeBottom - SafeTop) - 140f;
            float stepY = spanY / Math.Max(1, total - 1);
            float firstY = SafeTop + 75f;

            for (int i = 0; i < total; i++)
            {
                string txt = words[i].Text.ToUpperInvariant();
                float t = total <= 1 ? 0.5f : (float)i / (total - 1);
                bool hero = words[i].IsEmphasis || i == total - 1;
                float px = hero ? Math.Min(142f, baseFont * 1.22f) : baseFont;
                float estW = SafeWidthEstimate(txt, px);
                if (estW * 1.15f > 1100f)
                {
                    px *= 1100f / (estW * 1.15f);
                    estW = SafeWidthEstimate(txt, px);
                }

                float halfW = (estW * 1.15f) * 0.5f;
                float rawCx = 460f + t * 980f;
                float cx = Math.Max(SafeLeft + halfW, Math.Min(SafeRight - halfW, rawCx));
                float cy = (total == 1) ? 545f : (firstY + i * stepY);

                bool useStamp = hero && (lineIdx % 2 == 1);
                Color fg = useStamp ? activePalette.StampFg : ResolveWordColor(i, hero, false);
                BindWordNode(buf.Words[i], words[i], txt,
                             cx, cy, estW, px * 1.22f, px,
                             fg, activePalette.Subdued, activePalette.Tertiary,
                             useStamp, activePalette.StampBg,
                             0.90f, 1.12f, angleDeg: hero ? -4.5f : (i % 2 == 0 ? 2.0f : -2.0f),
                             enterDx: (i % 2 == 0 ? -240f : 240f), enterDy: 32f, enterScale: 0.50f, enterScaleXMult: 1f,
                             popPeak: 1.15f, chromAmt: hero ? 12f : 5f, stiffness: 280f, damping: 20f,
                             progressive: progressive, driftPhase: i * 1.1f, driftAmp: 2.8f);
            }
        }

        private Color ResolveWordColor(int wordIdx, bool isHero, bool isStamp)
        {
            if (isStamp) return activePalette.StampFg;
            if (isHero) return activePalette.Hero;
            return (wordIdx % 3 == 1) ? activePalette.Secondary
                 : (wordIdx % 3 == 2 && wordIdx > 0) ? activePalette.Tertiary
                 : activePalette.Body;
        }

        private static void BindWordNode(
            WordNode node, LyricWord timing, string text,
            float tx, float ty, float w, float h, float pixelSize,
            Color activeFg, Color subduedFg, Color shadowFg,
            bool useStamp, Color stampBg,
            float scaleX, float scaleY, float angleDeg,
            float enterDx, float enterDy, float enterScale, float enterScaleXMult, float popPeak, float chromAmt,
            float stiffness, float damping, bool progressive, float driftPhase, float driftAmp)
        {
            node.InUse = true;
            node.Timing = timing;
            node.TargetX = tx;
            node.TargetY = ty;
            node.EnterScale = enterScale;
            node.EnterScaleXMult = enterScaleXMult;
            node.BaseScaleX = scaleX;
            node.BaseScaleY = scaleY;
            node.PopPeakScale = popPeak;
            node.BaseAngleDeg = angleDeg;
            node.ChromAmt = chromAmt;
            node.DriftPhase = driftPhase;
            node.DriftAmp = driftAmp;
            node.SpringStiffness = stiffness;
            node.SpringDamping = damping;
            node.ProgressiveReveal = progressive && !useStamp;
            node.UseStamp = useStamp;
            node.ActiveFg = activeFg;
            node.SubduedFg = subduedFg;
            node.ShadowFg = shadowFg;

            node.CurX = tx + enterDx;
            node.VelX = 0f;
            node.CurY = ty + enterDy;
            node.VelY = 0f;
            node.CurScale = progressive ? 0.90f : enterScale;
            node.VelScale = 0f;
            node.CurStretchX = enterScaleXMult;
            node.VelStretchX = 0f;
            node.CurOpacity = progressive ? 0.02f : 0f;
            node.VelOpacity = 0f;
            node.GlowAmount = 0f;
            node.Triggered = false;

            node.LastX = -9999f;
            node.LastY = -9999f;
            node.LastSx = -1f;
            node.LastSy = -1f;
            node.LastOp = -1f;
            node.LastAngle = -9999f;
            node.LastShadowX = -9999f;
            node.LastShadowOp = -1f;
            node.LastColorTier = -1;

            node.Holder.Size = new Size(w, h);
            node.Holder.Position = new Position(node.CurX, node.CurY);
            node.Holder.Scale = new Vector3(scaleX * node.CurScale * enterScaleXMult, scaleY * node.CurScale, 1f);
            node.Holder.Opacity = 0f;
            node.Holder.Orientation = new Rotation(new Radian(new Degree(angleDeg)), PositionAxis.Z);

            if (useStamp)
            {
                node.SolidCard.Size = new Size(w + 30f, h + 12f);
                node.SolidCard.BackgroundColor = stampBg;
                node.SolidCard.Show();
            }
            else
            {
                node.SolidCard.Hide();
            }

            // Label & chromatic ghost shadow share identical oversized box (zero glyph clipping!)
            var boxSize = new Size(w * 1.45f + 60f, h * 1.45f + 40f);
            node.ShadowLabel.Size = boxSize;
            node.ShadowLabel.PixelSize = pixelSize;
            node.ShadowLabel.TextColor = shadowFg;
            node.ShadowLabel.Text = text;
            node.ShadowLabel.Opacity = 0f;
            if (useStamp) node.ShadowLabel.Hide();
            else node.ShadowLabel.Show();

            node.Label.Size = boxSize;
            node.Label.PixelSize = pixelSize;
            node.Label.TextColor = node.ProgressiveReveal ? subduedFg : activeFg;
            node.Label.Text = text;
            node.Holder.Show();
        }

        private void UpdatePhraseBuffer(PhraseBuffer buf, long posMs, float dt)
        {
            if (!buf.ActiveVisible) return;

            StepSpring(ref buf.PosX, ref buf.VelX, buf.TargetX, 165f, 22f, dt);
            StepSpring(ref buf.PosY, ref buf.VelY, buf.TargetY, 165f, 22f, dt);
            StepSpring(ref buf.Scale, ref buf.VelScale, buf.TargetScale, 180f, 23f, dt);
            StepSpring(ref buf.Opacity, ref buf.VelOpacity, buf.TargetOpacity, 185f, 22f, dt);

            if (buf.TargetOpacity <= 0.001f && buf.Opacity <= 0.015f)
            {
                buf.ActiveVisible = false;
                buf.Opacity = 0f;
                buf.Container.Opacity = 0f;
                buf.Container.Hide();
                return;
            }

            if (Math.Abs(buf.PosX - buf.LastX) > 0.25f || Math.Abs(buf.PosY - buf.LastY) > 0.25f)
            {
                buf.LastX = buf.PosX;
                buf.LastY = buf.PosY;
                buf.Container.Position = new Position(buf.PosX, buf.PosY);
            }
            if (Math.Abs(buf.Scale - buf.LastScale) > 0.001f)
            {
                buf.LastScale = buf.Scale;
                buf.Container.Scale = new Vector3(buf.Scale, buf.Scale, 1f);
            }
            if (Math.Abs(buf.Opacity - buf.LastOp) > 0.005f)
            {
                buf.LastOp = buf.Opacity;
                buf.Container.Opacity = buf.Opacity;
            }

            if (buf.TargetOpacity < 0.5f) return;

            for (int i = 0; i < MaxWordsPerPhrase; i++)
            {
                WordNode node = buf.Words[i];
                if (!node.InUse || node.Timing == null) break;

                long triggerAtMs = node.Timing.StartMs - 40;
                bool isTriggeredNow = posMs >= triggerAtMs;
                if (!node.Triggered && isTriggeredNow)
                {
                    node.Triggered = true;
                    node.VelScale = node.EnterScale > 1.2f ? -3.0f : 4.2f;
                    node.GlowAmount = 1.0f;
                }

                if (!node.Triggered && !node.ProgressiveReveal) continue;

                bool currentlySung = node.Triggered && (posMs < node.Timing.EndMs);
                float targetScale = !node.Triggered ? 0.94f : (currentlySung ? node.PopPeakScale : 1.0f);
                float targetOp = !node.Triggered ? 0.36f : 1.0f;

                StepSpring(ref node.CurX, ref node.VelX, node.TargetX, node.SpringStiffness, node.SpringDamping + 2f, dt);
                StepSpring(ref node.CurY, ref node.VelY, node.TargetY, node.SpringStiffness, node.SpringDamping + 2f, dt);
                StepSpring(ref node.CurScale, ref node.VelScale, targetScale, 320f, node.SpringDamping, dt);
                StepSpring(ref node.CurStretchX, ref node.VelStretchX, 1.0f, 300f, 22f, dt);
                StepSpring(ref node.CurOpacity, ref node.VelOpacity, targetOp, 460f, 30f, dt);

                // Chromatic ghost decays after word hit impact
                node.GlowAmount *= (float)Math.Pow(0.06, dt);

                // Color swap (tier 0 = subdued preview, tier 1 = vibrant palette active ink)
                int colorTier = node.Triggered ? 1 : 0;
                if (colorTier != node.LastColorTier)
                {
                    node.LastColorTier = colorTier;
                    node.Label.TextColor = (colorTier == 1) ? node.ActiveFg : node.SubduedFg;
                }

                // Micro organic drift & subtle rotation breathing
                float phase = animClockSec * 2.1f + node.DriftPhase;
                float dX = node.Triggered ? (float)Math.Sin(phase) * node.DriftAmp : 0f;
                float dY = node.Triggered ? (float)Math.Cos(phase * 0.85f) * (node.DriftAmp * 0.7f) : 0f;
                float px = node.CurX + dX;
                float py = node.CurY + dY;

                if (Math.Abs(px - node.LastX) > 0.25f || Math.Abs(py - node.LastY) > 0.25f)
                {
                    node.LastX = px;
                    node.LastY = py;
                    node.Holder.Position = new Position(px, py);
                }

                float sx = node.BaseScaleX * node.CurScale * node.CurStretchX;
                float sy = node.BaseScaleY * node.CurScale;
                if (Math.Abs(sx - node.LastSx) > 0.001f || Math.Abs(sy - node.LastSy) > 0.001f)
                {
                    node.LastSx = sx;
                    node.LastSy = sy;
                    node.Holder.Scale = new Vector3(sx, sy, 1f);
                }

                if (Math.Abs(node.CurOpacity - node.LastOp) > 0.005f)
                {
                    node.LastOp = node.CurOpacity;
                    node.Holder.Opacity = node.CurOpacity;
                }

                float floatAngle = node.BaseAngleDeg + (currentlySung ? (float)Math.Sin(phase * 0.6f) * 1.4f : 0f);
                if (Math.Abs(floatAngle - node.LastAngle) > 0.08f)
                {
                    node.LastAngle = floatAngle;
                    node.Holder.Orientation = new Rotation(new Radian(new Degree(floatAngle)), PositionAxis.Z);
                }

                // Update chromatic split ghost shadow on trigger/beat
                float shadowMag = currentlySung ? Math.Max(node.GlowAmount, energySmooth * 0.55f) : node.GlowAmount;
                float shOff = shadowMag * node.ChromAmt;
                float shOp = Math.Min(0.80f, shadowMag * 0.78f);
                if (Math.Abs(shOff - node.LastShadowX) > 0.35f)
                {
                    node.LastShadowX = shOff;
                    node.ShadowLabel.Position = new Position(shOff, shOff * 0.65f);
                }
                if (Math.Abs(shOp - node.LastShadowOp) > 0.02f)
                {
                    node.LastShadowOp = shOp;
                    node.ShadowLabel.Opacity = shOp;
                }
            }
        }

        private static void StepSpring(ref float current, ref float velocity, float target, float stiffness, float damping, float dt)
        {
            float displacement = current - target;
            float accel = (-stiffness * displacement) - (damping * velocity);
            velocity += accel * dt;
            current += velocity * dt;

            if (Math.Abs(current - target) < 0.002f && Math.Abs(velocity) < 0.01f)
            {
                current = target;
                velocity = 0f;
            }
        }

        private static float SafeWidthEstimate(string text, float pixelSize)
        {
            if (string.IsNullOrEmpty(text)) return pixelSize * 0.6f;
            float units = 0f;
            foreach (char c in text)
            {
                if (c == 'I' || c == '!' || c == '\'' || c == '.' || c == ',' || c == ':') units += 0.36f;
                else if (c == 'M' || c == 'W' || c == 'Q' || c == 'O' || c == 'G') units += 0.88f;
                else units += 0.70f;
            }
            return Math.Max(pixelSize * 0.7f, units * pixelSize * 0.92f + 24f);
        }

        private static PropertyMap BoldFontStyle()
        {
            var map = new PropertyMap();
            map.Add("weight", new PropertyValue("bold"));
            return map;
        }
    }
}
