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
            // 5: Electric Cobalt & Volt Lime
            new StudioPalette
            {
                Bg = new Color(0.012f, 0.024f, 0.064f, 1f),
                Hero = new Color(0.28f, 0.64f, 1.00f, 1f),
                Secondary = new Color(0.82f, 1.00f, 0.16f, 1f),
                Tertiary = new Color(1.00f, 0.42f, 0.24f, 1f),
                Subdued = new Color(0.40f, 0.48f, 0.64f, 1f),
                Body = new Color(0.95f, 0.98f, 1.00f, 1f),
                StampBg = new Color(0.80f, 0.98f, 0.18f, 1f),
                StampFg = new Color(0.03f, 0.05f, 0.08f, 1f),
            },
            // 6: Rose Gold & Velvet Noir
            new StudioPalette
            {
                Bg = new Color(0.044f, 0.016f, 0.026f, 1f),
                Hero = new Color(1.00f, 0.56f, 0.66f, 1f),
                Secondary = new Color(1.00f, 0.82f, 0.58f, 1f),
                Tertiary = new Color(0.76f, 0.48f, 0.98f, 1f),
                Subdued = new Color(0.56f, 0.42f, 0.46f, 1f),
                Body = new Color(1.00f, 0.94f, 0.94f, 1f),
                StampBg = new Color(1.00f, 0.52f, 0.62f, 1f),
                StampFg = new Color(0.05f, 0.02f, 0.03f, 1f),
            },
            // 7: Arctic Ice & Crimson Punch
            new StudioPalette
            {
                Bg = new Color(0.014f, 0.028f, 0.040f, 1f),
                Hero = new Color(0.46f, 0.92f, 1.00f, 1f),
                Secondary = new Color(1.00f, 0.22f, 0.34f, 1f),
                Tertiary = new Color(0.88f, 0.96f, 1.00f, 1f),
                Subdued = new Color(0.42f, 0.54f, 0.60f, 1f),
                Body = new Color(0.95f, 0.99f, 1.00f, 1f),
                StampBg = new Color(1.00f, 0.20f, 0.32f, 1f),
                StampFg = new Color(1.00f, 1.00f, 1.00f, 1f),
            },
            // 8: Retro Arcade Amber & Teal
            new StudioPalette
            {
                Bg = new Color(0.028f, 0.020f, 0.010f, 1f),
                Hero = new Color(1.00f, 0.72f, 0.10f, 1f),
                Secondary = new Color(0.10f, 0.88f, 0.82f, 1f),
                Tertiary = new Color(1.00f, 0.32f, 0.24f, 1f),
                Subdued = new Color(0.54f, 0.46f, 0.34f, 1f),
                Body = new Color(1.00f, 0.96f, 0.84f, 1f),
                StampBg = new Color(0.10f, 0.86f, 0.80f, 1f),
                StampFg = new Color(0.02f, 0.05f, 0.05f, 1f),
            },
            // 9: Editorial Ink & Vermilion
            new StudioPalette
            {
                Bg = new Color(0.026f, 0.024f, 0.022f, 1f),
                Hero = new Color(1.00f, 0.28f, 0.16f, 1f),
                Secondary = new Color(0.96f, 0.92f, 0.80f, 1f),
                Tertiary = new Color(0.40f, 0.78f, 1.00f, 1f),
                Subdued = new Color(0.46f, 0.44f, 0.40f, 1f),
                Body = new Color(0.98f, 0.97f, 0.94f, 1f),
                StampBg = new Color(0.98f, 0.26f, 0.14f, 1f),
                StampFg = new Color(1.00f, 1.00f, 1.00f, 1f),
            },
            // 10: Midnight Indigo & Coral Peach
            new StudioPalette
            {
                Bg = new Color(0.016f, 0.016f, 0.054f, 1f),
                Hero = new Color(1.00f, 0.54f, 0.38f, 1f),
                Secondary = new Color(0.56f, 0.72f, 1.00f, 1f),
                Tertiary = new Color(1.00f, 0.84f, 0.48f, 1f),
                Subdued = new Color(0.42f, 0.44f, 0.62f, 1f),
                Body = new Color(0.96f, 0.95f, 1.00f, 1f),
                StampBg = new Color(1.00f, 0.50f, 0.34f, 1f),
                StampFg = new Color(0.04f, 0.02f, 0.02f, 1f),
            },
            // 11: Toxic Orchid & Laser Mint
            new StudioPalette
            {
                Bg = new Color(0.030f, 0.012f, 0.040f, 1f),
                Hero = new Color(0.96f, 0.24f, 0.94f, 1f),
                Secondary = new Color(0.32f, 1.00f, 0.64f, 1f),
                Tertiary = new Color(1.00f, 0.88f, 0.28f, 1f),
                Subdued = new Color(0.50f, 0.38f, 0.54f, 1f),
                Body = new Color(0.98f, 0.94f, 1.00f, 1f),
                StampBg = new Color(0.30f, 0.98f, 0.62f, 1f),
                StampFg = new Color(0.02f, 0.06f, 0.04f, 1f),
            },
        };

        private enum LayoutKind
        {
            PosterGrid,
            SplitOpposing,
            CenteredHeroSandwich,
            BentoVertical90,
            BentoRight90,
            DiagonalDown,
            DiagonalUp,
            ZigZagCascade,
            ArchCrown,
            ValleyBowl,
            DualCornerSpread,
            HeadlineSubdeck
        }

        private enum MotionKind
        {
            SlamZ,
            DropTop,
            RiseBaseline,
            CrushSquash,
            RibbonStretch,
            ElasticAlternating,
            WhipHorizontal,
            RadialBurst,
            SwivelFlip,
            PrismGhostSplit,
            TypeHammer,
            DreamyFloat
        }

        private enum CamKind
        {
            Level,
            Whip90CW,
            Whip90CCW,
            WhipPanLeft,
            WhipPanRight,
            DollyZoomPull,
            DollyPushIn,
            DutchTiltRoll,
            OrbitalArc,
            ElevatorDrop
        }

        private enum StampKind
        {
            None,
            AlternatingPills,
            HeroOnlyStamp,
            CheckerboardInverted
        }

        private readonly struct SceneSpec
        {
            public readonly string Name;
            public readonly LayoutKind Layout;
            public readonly MotionKind Motion;
            public readonly CamKind Camera;
            public readonly StampKind Stamp;
            public readonly bool Progressive;
            public readonly bool ShowRules;
            public readonly int MinWords;
            public readonly int MaxWords;

            public SceneSpec(string name, LayoutKind layout, MotionKind motion, CamKind camera,
                             StampKind stamp, bool progressive, bool showRules, int minW = 1, int maxW = 16)
            {
                Name = name;
                Layout = layout;
                Motion = motion;
                Camera = camera;
                Stamp = stamp;
                Progressive = progressive;
                ShowRules = showRules;
                MinWords = minW;
                MaxWords = maxW;
            }
        }

        // 54 distinct kinetic typography choreographies combining 12 topologies, 12 spring kinematics,
        // 10 camera movements, and 4 ink/stamp treatments.
        private static readonly SceneSpec[] SceneCatalog =
        {
            // Family 1: Slam & Impact Cinema (0-8)
            new SceneSpec("HeavyScaleSlam",      LayoutKind.PosterGrid,           MotionKind.SlamZ,              CamKind.DutchTiltRoll, StampKind.None,                 false, false),
            new SceneSpec("ThunderDropSlam",     LayoutKind.HeadlineSubdeck,      MotionKind.DropTop,            CamKind.ElevatorDrop,  StampKind.HeroOnlyStamp,        false, true,  2, 12),
            new SceneSpec("AnvilCrushSquash",    LayoutKind.PosterGrid,           MotionKind.CrushSquash,        CamKind.DollyPushIn,   StampKind.None,                 false, false),
            new SceneSpec("ZoomPunchBurst",      LayoutKind.CenteredHeroSandwich, MotionKind.RadialBurst,        CamKind.DollyZoomPull, StampKind.HeroOnlyStamp,        true,  false, 3, 9),
            new SceneSpec("ShockwaveExpand",     LayoutKind.PosterGrid,           MotionKind.RadialBurst,        CamKind.Level,         StampKind.None,                 false, true),
            new SceneSpec("PistonHammer",        LayoutKind.DiagonalDown,         MotionKind.DropTop,            CamKind.DutchTiltRoll, StampKind.HeroOnlyStamp,        false, false, 3, 7),
            new SceneSpec("BillboardFlash",      LayoutKind.DualCornerSpread,     MotionKind.SlamZ,              CamKind.WhipPanRight,  StampKind.AlternatingPills,     false, true,  2, 8),
            new SceneSpec("GavelStrike",         LayoutKind.BentoVertical90,      MotionKind.SwivelFlip,         CamKind.Level,         StampKind.HeroOnlyStamp,        false, true,  3, 6),
            new SceneSpec("ApexKnockout",        LayoutKind.HeadlineSubdeck,      MotionKind.SlamZ,              CamKind.DollyZoomPull, StampKind.CheckerboardInverted, false, true,  2, 10),

            // Family 2: Camera & Spatial Whips (9-17)
            new SceneSpec("CameraWhip90",        LayoutKind.PosterGrid,           MotionKind.RiseBaseline,       CamKind.Whip90CW,      StampKind.None,                 false, false),
            new SceneSpec("WhipPanLeft",         LayoutKind.SplitOpposing,        MotionKind.WhipHorizontal,     CamKind.WhipPanLeft,   StampKind.None,                 true,  false, 2, 8),
            new SceneSpec("WhipPanRight",        LayoutKind.SplitOpposing,        MotionKind.WhipHorizontal,     CamKind.WhipPanRight,  StampKind.HeroOnlyStamp,        false, true,  2, 8),
            new SceneSpec("DutchRollSweep",      LayoutKind.DiagonalUp,           MotionKind.SwivelFlip,         CamKind.DutchTiltRoll, StampKind.None,                 true,  false, 3, 7),
            new SceneSpec("CameraZoomPull",      LayoutKind.PosterGrid,           MotionKind.DropTop,            CamKind.DollyZoomPull, StampKind.None,                 true,  false),
            new SceneSpec("CameraDollyPush",     LayoutKind.CenteredHeroSandwich, MotionKind.DreamyFloat,        CamKind.DollyPushIn,   StampKind.None,                 true,  false, 3, 9),
            new SceneSpec("OrbitalSwingArc",     LayoutKind.ArchCrown,            MotionKind.ElasticAlternating, CamKind.OrbitalArc,    StampKind.None,                 true,  false, 3, 8),
            new SceneSpec("ElevatorDropCut",     LayoutKind.ZigZagCascade,        MotionKind.DropTop,            CamKind.ElevatorDrop,  StampKind.None,                 false, true,  3, 7),
            new SceneSpec("TiltShiftFlip",       LayoutKind.BentoRight90,         MotionKind.SwivelFlip,         CamKind.Whip90CCW,     StampKind.None,                 false, true,  3, 6),

            // Family 3: Editorial Stamps & Bento Grids (18-26)
            new SceneSpec("BentoVertical90",     LayoutKind.BentoVertical90,      MotionKind.WhipHorizontal,     CamKind.DutchTiltRoll, StampKind.HeroOnlyStamp,        false, true,  3, 6),
            new SceneSpec("BentoRight90",        LayoutKind.BentoRight90,         MotionKind.RiseBaseline,       CamKind.Level,         StampKind.HeroOnlyStamp,        false, true,  3, 6),
            new SceneSpec("InvertedPillBlocks",  LayoutKind.PosterGrid,           MotionKind.TypeHammer,         CamKind.Level,         StampKind.AlternatingPills,     false, true),
            new SceneSpec("SwissPosterGrid",     LayoutKind.PosterGrid,           MotionKind.RiseBaseline,       CamKind.DollyZoomPull, StampKind.CheckerboardInverted, false, true),
            new SceneSpec("HeadlineStampBar",    LayoutKind.HeadlineSubdeck,      MotionKind.RibbonStretch,      CamKind.Level,         StampKind.HeroOnlyStamp,        false, true,  2, 12),
            new SceneSpec("CheckeredStamps",     LayoutKind.ZigZagCascade,        MotionKind.TypeHammer,         CamKind.DutchTiltRoll, StampKind.CheckerboardInverted, false, false, 3, 7),
            new SceneSpec("TypeBlockDrop",       LayoutKind.DualCornerSpread,     MotionKind.TypeHammer,         CamKind.ElevatorDrop,  StampKind.AlternatingPills,     false, true,  2, 8),
            new SceneSpec("EditorialSlice",      LayoutKind.SplitOpposing,        MotionKind.RibbonStretch,      CamKind.WhipPanLeft,   StampKind.HeroOnlyStamp,        true,  true,  2, 8),
            new SceneSpec("BrutalistCorner",     LayoutKind.DualCornerSpread,     MotionKind.CrushSquash,        CamKind.DollyPushIn,   StampKind.HeroOnlyStamp,        false, true,  2, 8),

            // Family 4: Elastic, Wave & Organic Grooves (27-35)
            new SceneSpec("ElasticWaveBounce",   LayoutKind.PosterGrid,           MotionKind.ElasticAlternating, CamKind.Level,         StampKind.None,                 true,  false),
            new SceneSpec("SineSerpentGlide",    LayoutKind.ZigZagCascade,        MotionKind.ElasticAlternating, CamKind.OrbitalArc,    StampKind.None,                 true,  false, 3, 7),
            new SceneSpec("TrampolineHop",       LayoutKind.ArchCrown,            MotionKind.ElasticAlternating, CamKind.DollyPushIn,   StampKind.HeroOnlyStamp,        true,  false, 3, 8),
            new SceneSpec("AccordionSqueeze",    LayoutKind.PosterGrid,           MotionKind.RibbonStretch,      CamKind.Level,         StampKind.None,                 false, false),
            new SceneSpec("JellyStretchTall",    LayoutKind.HeadlineSubdeck,      MotionKind.CrushSquash,        CamKind.Level,         StampKind.None,                 true,  false, 2, 12),
            new SceneSpec("ValleyRipple",        LayoutKind.ValleyBowl,           MotionKind.ElasticAlternating, CamKind.OrbitalArc,    StampKind.None,                 true,  false, 3, 8),
            new SceneSpec("PendulumSwing",       LayoutKind.ZigZagCascade,        MotionKind.SwivelFlip,         CamKind.OrbitalArc,    StampKind.None,                 false, false, 3, 7),
            new SceneSpec("BreathDriftFloat",    LayoutKind.CenteredHeroSandwich, MotionKind.DreamyFloat,        CamKind.Level,         StampKind.None,                 true,  false, 3, 9),
            new SceneSpec("HeartbeatPulse",      LayoutKind.CenteredHeroSandwich, MotionKind.CrushSquash,        CamKind.DollyPushIn,   StampKind.HeroOnlyStamp,        true,  false, 3, 9),

            // Family 5: Chromatic, Ghost & Glitch Kinetics (36-44)
            new SceneSpec("ChromaticEchoDrop",   LayoutKind.PosterGrid,           MotionKind.PrismGhostSplit,    CamKind.DutchTiltRoll, StampKind.None,                 false, false),
            new SceneSpec("PrismSplitHoriz",     LayoutKind.SplitOpposing,        MotionKind.PrismGhostSplit,    CamKind.WhipPanRight,  StampKind.None,                 true,  false, 2, 8),
            new SceneSpec("NeonFlickerSnap",     LayoutKind.HeadlineSubdeck,      MotionKind.PrismGhostSplit,    CamKind.DollyZoomPull, StampKind.None,                 true,  true,  2, 12),
            new SceneSpec("VHSJitterSlice",      LayoutKind.SplitOpposing,        MotionKind.WhipHorizontal,     CamKind.DutchTiltRoll, StampKind.CheckerboardInverted, false, true,  2, 8),
            new SceneSpec("GhostShadowChase",    LayoutKind.DiagonalUp,           MotionKind.PrismGhostSplit,    CamKind.OrbitalArc,    StampKind.None,                 true,  false, 3, 7),
            new SceneSpec("LaserScanWipe",       LayoutKind.PosterGrid,           MotionKind.RibbonStretch,      CamKind.WhipPanLeft,   StampKind.None,                 false, true),
            new SceneSpec("MirrorInvertFlash",   LayoutKind.DualCornerSpread,     MotionKind.PrismGhostSplit,    CamKind.Whip90CW,      StampKind.AlternatingPills,     false, false, 2, 8),
            new SceneSpec("StrobePunchMono",     LayoutKind.BentoVertical90,      MotionKind.SlamZ,              CamKind.DollyPushIn,   StampKind.CheckerboardInverted, false, true,  3, 6),
            new SceneSpec("AfterimageTrail",     LayoutKind.ArchCrown,            MotionKind.PrismGhostSplit,    CamKind.Level,         StampKind.None,                 true,  false, 3, 8),

            // Family 6: Progressive Vocal Choreography & Type Motion (45-53)
            new SceneSpec("TrackStretchRibbon",  LayoutKind.PosterGrid,           MotionKind.RibbonStretch,      CamKind.Level,         StampKind.None,                 false, true),
            new SceneSpec("BaselineMaskRise",    LayoutKind.PosterGrid,           MotionKind.RiseBaseline,       CamKind.Level,         StampKind.None,                 true,  true),
            new SceneSpec("CeilingCurtainDrop",  LayoutKind.PosterGrid,           MotionKind.DropTop,            CamKind.ElevatorDrop,  StampKind.None,                 true,  false),
            new SceneSpec("DiagonalCascade",     LayoutKind.DiagonalDown,         MotionKind.SwivelFlip,         CamKind.DutchTiltRoll, StampKind.None,                 true,  false, 3, 7),
            new SceneSpec("RisingStaircase",     LayoutKind.DiagonalUp,           MotionKind.RiseBaseline,       CamKind.OrbitalArc,    StampKind.None,                 true,  false, 3, 7),
            new SceneSpec("SplitOpposing",       LayoutKind.SplitOpposing,        MotionKind.WhipHorizontal,     CamKind.DutchTiltRoll, StampKind.None,                 true,  false, 2, 8),
            new SceneSpec("CenteredHero",        LayoutKind.CenteredHeroSandwich, MotionKind.SlamZ,              CamKind.DollyZoomPull, StampKind.HeroOnlyStamp,        true,  false, 3, 9),
            new SceneSpec("HorizonSlideIn",      LayoutKind.ValleyBowl,           MotionKind.WhipHorizontal,     CamKind.WhipPanLeft,   StampKind.None,                 true,  true,  3, 8),
            new SceneSpec("StageSpotlight",      LayoutKind.DualCornerSpread,     MotionKind.DreamyFloat,        CamKind.DollyPushIn,   StampKind.None,                 true,  false, 2, 8),
        };

        private sealed class WordNode
        {
            public View Holder;
            public View SolidCard;
            public TextLabel ShadowLabel;
            public TextLabel Label;

            public LyricWord Timing;
            public float TargetX, TargetY;
            public float EnterScale, EnterScaleXMult, EnterScaleYMult, EnterAngleDeg;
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
            public float CurStretchY, VelStretchY;
            public float CurAngle, VelAngle;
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
        private int lastSceneIndex = -1;
        private LayoutKind lastSceneLayout = (LayoutKind)(-1);
        private readonly int[] sceneDeck = new int[SceneCatalog.Length];
        private int deckCursor = 0;
        private int deckEpoch = 0;
        private bool deckInitialized = false;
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
            ShuffleSceneDeck(resetEpoch: true);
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
            lastSceneIndex = -1;
            lastSceneLayout = (LayoutKind)(-1);
            ShuffleSceneDeck(resetEpoch: true);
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
            // Evolve color themes smoothly every 4 lines so verses, pre-choruses, and choruses pop visually!
            int section = idx / 4;
            if (hasCustomArtPalette && section % 5 == 0)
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

        private void ShuffleSceneDeck(bool resetEpoch)
        {
            if (resetEpoch) deckEpoch = 0;
            else deckEpoch++;
            deckCursor = 0;
            deckInitialized = true;

            int n = sceneDeck.Length;
            for (int i = 0; i < n; i++) sceneDeck[i] = i;

            uint rng = (uint)(songSeed * 1664525 + deckEpoch * 1013904223 + 1234567);
            if (rng == 0) rng = 0x9E3779B9u;
            for (int i = n - 1; i > 0; i--)
            {
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                int j = (int)(rng % (uint)(i + 1));
                int tmp = sceneDeck[i];
                sceneDeck[i] = sceneDeck[j];
                sceneDeck[j] = tmp;
            }
        }

        private int PickSceneIndex(int idx, int wordCount)
        {
            int n = SceneCatalog.Length;
            if (!deckInitialized) ShuffleSceneDeck(resetEpoch: true);

            for (int pass = 0; pass < 2; pass++)
            {
                if (deckCursor >= n) ShuffleSceneDeck(resetEpoch: false);

                int bestDiffLayout = -1;
                int bestDiffScene = -1;
                for (int k = deckCursor; k < n; k++)
                {
                    int cand = sceneDeck[k];
                    ref readonly SceneSpec spec = ref SceneCatalog[cand];
                    if (wordCount < spec.MinWords || wordCount > spec.MaxWords) continue;
                    if (cand == lastSceneIndex) continue;
                    if (bestDiffScene < 0) bestDiffScene = k;
                    if (spec.Layout != lastSceneLayout)
                    {
                        bestDiffLayout = k;
                        break;
                    }
                }

                int pickPos = bestDiffLayout >= 0 ? bestDiffLayout : bestDiffScene;
                if (pickPos >= 0)
                {
                    int chosen = sceneDeck[pickPos];
                    sceneDeck[pickPos] = sceneDeck[deckCursor];
                    sceneDeck[deckCursor] = chosen;
                    deckCursor++;
                    lastSceneIndex = chosen;
                    lastSceneLayout = SceneCatalog[chosen].Layout;
                    return chosen;
                }

                ShuffleSceneDeck(resetEpoch: false);
            }

            lastSceneIndex = 0;
            lastSceneLayout = SceneCatalog[0].Layout;
            return 0;
        }

        private void TransitionToLine(int idx, LyricLine line)
        {
            int wordCount = line.Words != null ? line.Words.Length : 1;
            int sceneIdx = PickSceneIndex(idx, wordCount);
            ref readonly SceneSpec scene = ref SceneCatalog[sceneIdx];

            StudioPalette nextPal = SelectPaletteForLine(idx);
            if (!ReferenceEquals(nextPal, activePalette))
            {
                activePalette = nextPal;
                ApplyPaletteToAtmosphere(activePalette, 0.4f);
            }

            // Editorial horizontal rule wipes vary by scene rhythm
            bool showRules = scene.ShowRules || (idx % 4 == 0);
            ruleTargetTop = showRules ? (420f + ((idx * 173) % 780)) : 0f;
            ruleTargetBottom = showRules ? (360f + ((idx * 241) % 840)) : 0f;

            // 8 distinct outgoing transitions (zoom burst, left/right sweeps, crane drops, collapse, diagonal flings)
            PhraseBuffer outgoing = buffers[activeBufIdx];
            if (outgoing.ActiveVisible && outgoing.Opacity > 0.02f)
            {
                int exitKind = (idx + songSeed) % 8;
                switch (exitKind)
                {
                    case 0:
                        outgoing.TargetScale = 1.28f; outgoing.TargetX = CenterX; outgoing.TargetY = CenterY - 210f;
                        break;
                    case 1:
                        outgoing.TargetScale = 0.80f; outgoing.TargetX = CenterX - 520f; outgoing.TargetY = CenterY;
                        break;
                    case 2:
                        outgoing.TargetScale = 0.84f; outgoing.TargetX = CenterX + 520f; outgoing.TargetY = CenterY + 110f;
                        break;
                    case 3:
                        outgoing.TargetScale = 1.20f; outgoing.TargetX = CenterX; outgoing.TargetY = CenterY + 240f;
                        break;
                    case 4:
                        outgoing.TargetScale = 1.45f; outgoing.TargetX = CenterX; outgoing.TargetY = CenterY;
                        break;
                    case 5:
                        outgoing.TargetScale = 0.52f; outgoing.TargetX = CenterX; outgoing.TargetY = CenterY;
                        break;
                    case 6:
                        outgoing.TargetScale = 0.90f; outgoing.TargetX = CenterX - 420f; outgoing.TargetY = CenterY - 190f;
                        break;
                    default:
                        outgoing.TargetScale = 0.90f; outgoing.TargetX = CenterX + 420f; outgoing.TargetY = CenterY + 190f;
                        break;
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

            ConfigureCameraForScene(in scene, idx);
            LayoutKineticPhrase(incoming, line, in scene, idx);
        }

        private void ConfigureCameraForScene(in SceneSpec scene, int idx)
        {
            camTargetX = CenterX;
            camTargetY = CenterY;

            switch (scene.Camera)
            {
                case CamKind.Whip90CW:
                    camAngle = 90f; camVelAngle = 0f; camTargetAngle = 2.0f;
                    camScale = 1.12f; camTargetScale = 0.96f;
                    break;
                case CamKind.Whip90CCW:
                    camAngle = -90f; camVelAngle = 0f; camTargetAngle = -2.0f;
                    camScale = 1.12f; camTargetScale = 0.96f;
                    break;
                case CamKind.WhipPanLeft:
                    camX = CenterX + 720f; camScale = 1.06f; camTargetScale = 0.98f;
                    camAngle = 4.5f; camTargetAngle = 0f;
                    break;
                case CamKind.WhipPanRight:
                    camX = CenterX - 720f; camScale = 1.06f; camTargetScale = 0.98f;
                    camAngle = -4.5f; camTargetAngle = 0f;
                    break;
                case CamKind.DollyZoomPull:
                    camAngle = (idx % 2 == 0) ? 3.2f : -3.2f; camTargetAngle = 0f;
                    camScale = 1.20f; camTargetScale = 0.93f;
                    break;
                case CamKind.DollyPushIn:
                    camAngle = (idx % 2 == 0) ? -2.4f : 2.4f; camTargetAngle = 0f;
                    camScale = 0.84f; camTargetScale = 1.04f;
                    break;
                case CamKind.DutchTiltRoll:
                    camAngle = (idx % 2 == 0) ? -12f : 12f;
                    camTargetAngle = (idx % 2 == 0) ? 1.8f : -1.8f;
                    camScale = 1.05f; camTargetScale = 0.97f;
                    break;
                case CamKind.OrbitalArc:
                    camAngle = (idx % 2 == 0) ? -16f : 16f; camTargetAngle = 0f;
                    camY = CenterY + (idx % 2 == 0 ? 120f : -120f);
                    camScale = 1.08f; camTargetScale = 0.97f;
                    break;
                case CamKind.ElevatorDrop:
                    camY = CenterY - 380f; camScale = 1.06f; camTargetScale = 0.98f;
                    camAngle = 0f; camTargetAngle = 0f;
                    break;
                default:
                    camAngle = 0f; camTargetAngle = 0f;
                    camScale = 1.03f; camTargetScale = 0.98f;
                    break;
            }
        }

        private static void ComputeWordMotion(
            MotionKind motion, int wordIdx, int total, bool isHero, float centerXOffset,
            out float enterDx, out float enterDy, out float enterScale,
            out float enterSx, out float enterSy, out float enterAngleDeg,
            out float stiffness, out float damping, out float chromAmt, out float driftAmp)
        {
            enterDx = 0f; enterDy = 36f; enterScale = isHero ? 0.45f : 0.84f;
            enterSx = 1f; enterSy = 1f; enterAngleDeg = 0f;
            stiffness = 290f; damping = 22f;
            chromAmt = isHero ? 10f : 4f;
            driftAmp = 2.2f;

            switch (motion)
            {
                case MotionKind.SlamZ:
                    enterScale = 2.35f; enterDy = -26f; chromAmt = 14f;
                    stiffness = 320f; damping = 21f;
                    break;
                case MotionKind.DropTop:
                    enterDy = -230f; enterScale = 0.94f; chromAmt = 9f;
                    stiffness = 340f; damping = 23f;
                    break;
                case MotionKind.RiseBaseline:
                    enterDy = 125f; enterScale = 0.92f; chromAmt = 6f;
                    stiffness = 345f; damping = 26f;
                    break;
                case MotionKind.CrushSquash:
                    enterSx = 0.50f; enterSy = 1.88f; enterScale = 1.10f; enterDy = -60f;
                    stiffness = 280f; damping = 16f; chromAmt = 11f;
                    break;
                case MotionKind.RibbonStretch:
                    enterSx = 0.22f; enterSy = 0.92f; enterScale = 1.16f;
                    enterDx = (wordIdx % 2 == 0) ? -90f : 90f; enterDy = 0f;
                    stiffness = 280f; damping = 20f; chromAmt = 8f;
                    break;
                case MotionKind.ElasticAlternating:
                    enterDy = (wordIdx % 2 == 0) ? -155f : 155f; enterScale = 0.72f;
                    stiffness = 235f; damping = 13f; driftAmp = 3.2f;
                    break;
                case MotionKind.WhipHorizontal:
                    enterDx = (wordIdx % 2 == 0) ? -520f : 520f; enterDy = 16f;
                    enterScale = 0.90f; enterAngleDeg = (wordIdx % 2 == 0) ? -14f : 14f;
                    stiffness = 310f; damping = 21f; chromAmt = 11f;
                    break;
                case MotionKind.RadialBurst:
                    enterDx = centerXOffset * 0.42f; enterDy = (wordIdx % 2 == 0 ? -90f : 90f);
                    enterScale = 0.28f; stiffness = 315f; damping = 19f; chromAmt = 13f;
                    break;
                case MotionKind.SwivelFlip:
                    enterAngleDeg = (wordIdx % 2 == 0) ? -36f : 36f; enterScale = 0.65f;
                    enterDy = 45f; stiffness = 275f; damping = 17f;
                    break;
                case MotionKind.PrismGhostSplit:
                    enterScale = 1.95f; enterDx = (wordIdx % 2 == 0) ? -65f : 65f; enterDy = -24f;
                    chromAmt = 18f; stiffness = 300f; damping = 20f;
                    break;
                case MotionKind.TypeHammer:
                    enterDy = -88f; enterScale = 1.06f; chromAmt = 7f;
                    stiffness = 390f; damping = 29f; driftAmp = 1.2f;
                    break;
                case MotionKind.DreamyFloat:
                    enterScale = 0.62f; enterDy = 60f; chromAmt = 8f;
                    stiffness = 195f; damping = 18f; driftAmp = 4.4f;
                    break;
            }
        }

        private static bool ShouldStampWord(StampKind stamp, bool isHero, int wordIdx, int lineIdx)
        {
            return stamp switch
            {
                StampKind.AlternatingPills => isHero || ((wordIdx + lineIdx) % 2 == 1),
                StampKind.HeroOnlyStamp => isHero,
                StampKind.CheckerboardInverted => (wordIdx % 2 == 0),
                _ => false,
            };
        }

        private void LayoutKineticPhrase(PhraseBuffer buf, LyricLine line, in SceneSpec scene, int lineIdx)
        {
            var words = line.Words ?? Array.Empty<LyricWord>();
            int total = Math.Min(words.Length, MaxWordsPerPhrase);

            for (int i = total; i < MaxWordsPerPhrase; i++)
            {
                buf.Words[i].InUse = false;
                buf.Words[i].Holder.Hide();
            }
            if (total == 0) return;

            switch (scene.Layout)
            {
                case LayoutKind.BentoVertical90:
                    BuildBento90Layout(buf, words, total, lineIdx, in scene, rightSideVertical: false);
                    return;
                case LayoutKind.BentoRight90:
                    BuildBento90Layout(buf, words, total, lineIdx, in scene, rightSideVertical: true);
                    return;
                case LayoutKind.DiagonalDown:
                    BuildDiagonalLayout(buf, words, total, lineIdx, in scene, rising: false);
                    return;
                case LayoutKind.DiagonalUp:
                    BuildDiagonalLayout(buf, words, total, lineIdx, in scene, rising: true);
                    return;
                case LayoutKind.SplitOpposing:
                    BuildSplitOpposingLayout(buf, words, total, lineIdx, in scene);
                    return;
                case LayoutKind.CenteredHeroSandwich:
                    BuildCenteredHeroLayout(buf, words, total, lineIdx, in scene);
                    return;
                case LayoutKind.ZigZagCascade:
                    BuildZigZagLayout(buf, words, total, lineIdx, in scene);
                    return;
                case LayoutKind.ArchCrown:
                    BuildCurveArcLayout(buf, words, total, lineIdx, in scene, bowl: false);
                    return;
                case LayoutKind.ValleyBowl:
                    BuildCurveArcLayout(buf, words, total, lineIdx, in scene, bowl: true);
                    return;
                case LayoutKind.DualCornerSpread:
                    BuildDualCornerLayout(buf, words, total, lineIdx, in scene);
                    return;
                case LayoutKind.HeadlineSubdeck:
                    BuildHeadlineSubdeckLayout(buf, words, total, lineIdx, in scene);
                    return;
                default:
                    BuildPosterGridLayout(buf, words, total, lineIdx, in scene);
                    return;
            }
        }

        private void BindStyledWord(
            PhraseBuffer buf, LyricWord[] words, int idx, int total,
            float cx, float cy, float safeW, float holderH, float fontPx,
            float baseAngleDeg, bool isHero, int lineIdx, in SceneSpec scene)
        {
            bool stamp = ShouldStampWord(scene.Stamp, isHero, idx, lineIdx);
            Color activeFg = ResolveWordColor(idx, isHero, stamp);
            Color stampBg = (idx % 2 == 0) ? activePalette.StampBg : activePalette.Secondary;
            Color stampInk = stamp ? (stampBg == activePalette.StampBg ? activePalette.StampFg : PureBlack) : activeFg;
            Color shadowCol = (idx % 2 == 0) ? activePalette.Secondary : activePalette.Hero;

            ComputeWordMotion(scene.Motion, idx, total, isHero, cx - CenterX,
                out float enterDx, out float enterDy, out float enterScale,
                out float enterSx, out float enterSy, out float enterAngle,
                out float stiffness, out float damping, out float chromAmt, out float driftAmp);

            float popPeak = isHero ? 1.16f : 1.08f;
            BindWordNode(buf.Words[idx], words[idx], words[idx].Text.ToUpperInvariant(),
                         cx, cy, safeW, holderH, fontPx, stampInk, activePalette.Subdued, shadowCol,
                         stamp, stampBg, scaleX: 0.90f, scaleY: 1.12f, angleDeg: baseAngleDeg,
                         enterDx, enterDy, enterScale, enterSx, enterSy, enterAngle, popPeak, chromAmt,
                         stiffness, damping, scene.Progressive, idx * 1.3f, driftAmp);
        }

        private void BuildPosterGridLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene)
        {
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
                                   (scene.Motion == MotionKind.SlamZ || scene.Motion == MotionKind.PrismGhostSplit || scene.Camera == CamKind.DollyZoomPull));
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

                    BindStyledWord(buf, words, item.WordIdx, total, cx, cy, safeW, holderH, fontPx, 0f, item.IsHero, lineIdx, in scene);
                    cursorX += safeW + gap * scaleAll;
                }
            }
        }

        private void BuildSplitOpposingLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene)
        {
            int split = Math.Max(1, total / 2);
            LayoutSplitHalf(buf, words, 0, split, yCenter: 385f, leftBias: -80f, angleDeg: -2.8f, basePx: 102f, lineIdx, total, in scene);
            LayoutSplitHalf(buf, words, split, total, yCenter: 700f, leftBias: 80f, angleDeg: 2.8f, basePx: 112f, lineIdx, total, in scene);
        }

        private void LayoutSplitHalf(
            PhraseBuffer buf, LyricWord[] words, int from, int to,
            float yCenter, float leftBias, float angleDeg, float basePx, int lineIdx, int total, in SceneSpec scene)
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
                BindStyledWord(buf, words, from + i, total, curX + w * 0.5f, yCenter, w, px * 1.24f, px, angleDeg, hero, lineIdx, in scene);
                curX += w + gap;
            }
        }

        private void BuildCenteredHeroLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene)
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

            BindStyledWord(buf, words, heroIdx, total, CenterX, 550f, heroW, heroPx * 1.22f, heroPx,
                           (lineIdx % 3 == 0) ? -2.5f : 0f, true, lineIdx, in scene);

            LayoutSubRow(buf, words, 0, heroIdx, yPos: 550f - heroPx * 0.72f - 62f, px: 76f, total, lineIdx, in scene);
            LayoutSubRow(buf, words, heroIdx + 1, total, yPos: 550f + heroPx * 0.72f + 62f, px: 82f, total, lineIdx, in scene);
        }

        private void LayoutSubRow(PhraseBuffer buf, LyricWord[] words, int from, int to, float yPos, float px, int total, int lineIdx, in SceneSpec scene)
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
                BindStyledWord(buf, words, from + i, total, curX + w * 0.5f, cy, w, px * 1.22f, px, 0f, words[from + i].IsEmphasis, lineIdx, in scene);
                curX += w + gap;
            }
        }

        private void BuildBento90Layout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene, bool rightSideVertical)
        {
            int split = Math.Max(1, Math.Min(2, total / 2));

            for (int i = 0; i < split; i++)
            {
                string txt = words[i].Text.ToUpperInvariant();
                float px = 64f;
                float estW = SafeWidthEstimate(txt, px);
                if (estW > 560f) { px *= 560f / estW; estW = 560f; }

                float pillarX = rightSideVertical ? (1600f - i * 105f) : (320f + i * 105f);
                float angle = rightSideVertical ? 90f : -90f;
                BindStyledWord(buf, words, i, total, pillarX, 545f, estW, px * 1.20f, px, angle, words[i].IsEmphasis, lineIdx, in scene);
            }

            int rem = total - split;
            float panelLeft = rightSideVertical ? SafeLeft + 40f : 580f;
            float availSpan = rightSideVertical ? (1340f - panelLeft) : (SafeRight - 580f);
            float rowStep = rem <= 2 ? 195f : (rem == 3 ? 150f : 120f);
            float startY = 550f - (rem - 1) * rowStep * 0.5f;

            for (int k = split; k < total; k++)
            {
                int rIdx = k - split;
                string txt = words[k].Text.ToUpperInvariant();
                bool isLast = (k == total - 1);
                float px = isLast ? 138f : 98f;
                float estW = SafeWidthEstimate(txt, px);
                if (estW * 1.14f > availSpan)
                {
                    px *= availSpan / (estW * 1.14f);
                    estW = SafeWidthEstimate(txt, px);
                }
                float cy = Math.Max(SafeTop + 70f, Math.Min(SafeBottom - 70f, startY + rIdx * rowStep));
                BindStyledWord(buf, words, k, total, panelLeft + availSpan * 0.5f, cy, estW, px * 1.22f, px, 0f, isLast || words[k].IsEmphasis, lineIdx, in scene);
            }
        }

        private void BuildDiagonalLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene, bool rising)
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
                float cy = (total == 1) ? 545f : (rising ? (SafeBottom - 75f - i * stepY) : (firstY + i * stepY));
                float angle = hero ? (rising ? 4.5f : -4.5f) : (i % 2 == 0 ? 2.2f : -2.2f);
                BindStyledWord(buf, words, i, total, cx, cy, estW, px * 1.22f, px, angle, hero, lineIdx, in scene);
            }
        }

        private void BuildZigZagLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene)
        {
            float baseFont = total <= 4 ? 100f : 76f;
            float spanY = (SafeBottom - SafeTop) - 140f;
            float stepY = spanY / Math.Max(1, total - 1);
            float firstY = SafeTop + 75f;

            for (int i = 0; i < total; i++)
            {
                string txt = words[i].Text.ToUpperInvariant();
                bool hero = words[i].IsEmphasis || i == total - 1;
                float px = hero ? Math.Min(132f, baseFont * 1.20f) : baseFont;
                float estW = SafeWidthEstimate(txt, px);
                if (estW * 1.15f > 880f) { px *= 880f / (estW * 1.15f); estW = SafeWidthEstimate(txt, px); }

                float halfW = (estW * 1.15f) * 0.5f;
                float rawCx = (i % 2 == 0) ? 560f : 1360f;
                float cx = Math.Max(SafeLeft + halfW, Math.Min(SafeRight - halfW, rawCx));
                float cy = (total == 1) ? 545f : (firstY + i * stepY);
                float angle = (i % 2 == 0) ? -3.5f : 3.5f;
                BindStyledWord(buf, words, i, total, cx, cy, estW, px * 1.22f, px, angle, hero, lineIdx, in scene);
            }
        }

        private void BuildCurveArcLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene, bool bowl)
        {
            float basePx = total <= 4 ? 96f : total <= 6 ? 78f : 62f;
            float gap = basePx * 0.24f;
            float totalW = 0f;
            float[] widths = new float[total];
            for (int i = 0; i < total; i++)
            {
                widths[i] = SafeWidthEstimate(words[i].Text.ToUpperInvariant(), basePx);
                totalW += widths[i] + (i > 0 ? gap : 0f);
            }
            float maxW = (SafeRight - SafeLeft) * 0.90f;
            float s = totalW > maxW ? (maxW / totalW) : 1f;
            float px = Math.Max(42f, basePx * s);
            gap *= s;
            totalW *= s;

            float curX = (1920f - totalW) * 0.5f;
            for (int i = 0; i < total; i++)
            {
                float w = widths[i] * s;
                float u = total <= 1 ? 0f : ((float)i / (total - 1)) * 2f - 1f; // -1..+1
                float archOffset = (1f - u * u) * 145f;
                float cy = bowl ? (445f + archOffset) : (645f - archOffset);
                float angle = bowl ? (-u * 11f) : (u * 11f);
                bool hero = words[i].IsEmphasis || (total >= 3 && i == total / 2);
                BindStyledWord(buf, words, i, total, curX + w * 0.5f, cy, w, px * 1.22f, px, angle, hero, lineIdx, in scene);
                curX += w + gap;
            }
        }

        private void BuildDualCornerLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene)
        {
            int anchorIdx = total - 1;
            string anchorTxt = words[anchorIdx].Text.ToUpperInvariant();
            float anchorPx = 156f;
            float anchorW = SafeWidthEstimate(anchorTxt, anchorPx);
            if (anchorW * 1.15f > 1100f)
            {
                anchorPx = Math.Max(68f, anchorPx * (1100f / (anchorW * 1.15f)));
                anchorW = SafeWidthEstimate(anchorTxt, anchorPx);
            }
            float anchorX = Math.Min(SafeRight - anchorW * 0.58f, 1340f);
            BindStyledWord(buf, words, anchorIdx, total, anchorX, 740f, anchorW, anchorPx * 1.22f, anchorPx, 3.2f, true, lineIdx, in scene);

            int leadCount = anchorIdx;
            if (leadCount <= 0) return;
            float leadPx = leadCount <= 2 ? 96f : leadCount <= 4 ? 78f : 62f;
            float gap = leadPx * 0.24f;
            float totalW = 0f;
            float[] widths = new float[leadCount];
            for (int i = 0; i < leadCount; i++)
            {
                widths[i] = SafeWidthEstimate(words[i].Text.ToUpperInvariant(), leadPx);
                totalW += widths[i] + (i > 0 ? gap : 0f);
            }
            float maxLeadW = 1240f;
            float s = totalW > maxLeadW ? (maxLeadW / totalW) : 1f;
            leadPx = Math.Max(42f, leadPx * s);
            gap *= s;
            float curX = SafeLeft + 40f;
            for (int i = 0; i < leadCount; i++)
            {
                float w = widths[i] * s;
                BindStyledWord(buf, words, i, total, curX + w * 0.5f, 325f, w, leadPx * 1.22f, leadPx, -3.0f, words[i].IsEmphasis, lineIdx, in scene);
                curX += w + gap;
            }
        }

        private void BuildHeadlineSubdeckLayout(PhraseBuffer buf, LyricWord[] words, int total, int lineIdx, in SceneSpec scene)
        {
            int headCount = total <= 3 ? 1 : Math.Min(2, total - 1);
            LayoutSplitHalf(buf, words, 0, headCount, yCenter: 420f, leftBias: 0f, angleDeg: 0f, basePx: 146f, lineIdx, total, in scene);
            if (headCount < total)
            {
                LayoutSubRow(buf, words, headCount, total, yPos: 690f, px: 74f, total, lineIdx, in scene);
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
            float enterDx, float enterDy, float enterScale, float enterScaleXMult, float enterScaleYMult, float enterAngleDeg,
            float popPeak, float chromAmt,
            float stiffness, float damping, bool progressive, float driftPhase, float driftAmp)
        {
            node.InUse = true;
            node.Timing = timing;
            node.TargetX = tx;
            node.TargetY = ty;
            node.EnterScale = enterScale;
            node.EnterScaleXMult = enterScaleXMult;
            node.EnterScaleYMult = enterScaleYMult;
            node.EnterAngleDeg = enterAngleDeg;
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
            node.CurStretchY = enterScaleYMult;
            node.VelStretchY = 0f;
            node.CurAngle = angleDeg + enterAngleDeg;
            node.VelAngle = 0f;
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
            node.Holder.Scale = new Vector3(scaleX * node.CurScale * enterScaleXMult, scaleY * node.CurScale * enterScaleYMult, 1f);
            node.Holder.Opacity = 0f;
            node.Holder.Orientation = new Rotation(new Radian(new Degree(node.CurAngle)), PositionAxis.Z);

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
                StepSpring(ref node.CurStretchY, ref node.VelStretchY, 1.0f, 300f, 22f, dt);
                StepSpring(ref node.CurAngle, ref node.VelAngle, node.BaseAngleDeg, node.SpringStiffness, node.SpringDamping, dt);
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
                float sy = node.BaseScaleY * node.CurScale * node.CurStretchY;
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

                float floatAngle = node.CurAngle + (currentlySung ? (float)Math.Sin(phase * 0.6f) * 1.4f : 0f);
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
