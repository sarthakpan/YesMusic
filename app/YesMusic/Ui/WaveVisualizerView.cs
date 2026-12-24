using System;
using System.Runtime.InteropServices;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace YesMusic.Ui
{
    /// <summary>
    /// 60 FPS GPU-accelerated circular multi-ring wave visualizer rendered with a custom DALi GLSL shader.
    /// Zero bitmaps or radial bar sticks: 11 concentric neon contour waves smoothly deform outward around
    /// the 360-degree circle according to real-time sub-bass, kick, mid/vocal, presence, and treble energy.
    /// </summary>
    public sealed class WaveVisualizerView : View
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct QuadVertex
        {
            public float X;
            public float Y;
        }

        private const string VertexShader = @"
attribute mediump vec2 aPosition;
uniform mediump mat4 uMvpMatrix;
uniform mediump vec3 uSize;
varying mediump vec2 vUv;
void main()
{
    mediump vec4 pos = vec4(aPosition, 0.0, 1.0);
    pos.xyz *= uSize;
    gl_Position = uMvpMatrix * pos;
    vUv = aPosition + vec2(0.5);
}
";

        private const string FragmentShader = @"
precision highp float;
uniform mediump vec4 uBandsA; // x=SubBass, y=KickBass, z=LowMid, w=Vocals
uniform mediump vec4 uBandsB; // x=Presence, y=UpperMid, z=Brilliance, w=HiHatAir
uniform mediump vec4 uAudio;  // x=Loudness, y=Transient, z=Phase, w=IsPlaying
varying mediump vec2 vUv;

mediump vec3 neonGradient(mediump float angle)
{
    mediump float deg = mod(degrees(angle) + 360.0, 360.0);
    if (deg < 90.0)
    {
        mediump float t = deg / 90.0;
        return mix(vec3(0.0, 0.94, 1.0), vec3(0.16, 0.55, 1.0), t);
    }
    if (deg < 180.0)
    {
        mediump float t = (deg - 90.0) / 90.0;
        return mix(vec3(0.16, 0.55, 1.0), vec3(0.66, 0.22, 1.0), t);
    }
    if (deg < 255.0)
    {
        mediump float t = (deg - 180.0) / 75.0;
        return mix(vec3(0.66, 0.22, 1.0), vec3(1.0, 0.18, 0.58), t);
    }
    if (deg < 315.0)
    {
        mediump float t = (deg - 255.0) / 60.0;
        return mix(vec3(1.0, 0.18, 0.58), vec3(0.0, 0.90, 0.72), t);
    }
    mediump float t = (deg - 315.0) / 45.0;
    return mix(vec3(0.0, 0.90, 0.72), vec3(0.0, 0.94, 1.0), t);
}

mediump float lobeWeight(mediump float a, mediump float center)
{
    mediump float c = 0.5 + 0.5 * cos(a - center);
    mediump float c2 = c * c;
    mediump float c4 = c2 * c2;
    return c4 * c4 * c2; // Narrow crisp PC-spectrum mountain peak (cos^10)
}

void main()
{
    mediump vec2 p = (vUv - vec2(0.5)) * 2.0;
    mediump float r = length(p);
    if (r < 0.42 || r > 0.995)
    {
        gl_FragColor = vec4(0.0);
        return;
    }

    mediump float a = atan(p.y, p.x + 0.00001);
    mediump float ph = uAudio.z;
    mediump float loud = uAudio.x;
    mediump float trans = uAudio.y;
    mediump float playing = uAudio.w;

    // 8 crisp directional MHz frequency peaks around the circle (instant punch, tight waist)
    mediump float b0 = clamp(uBandsA.x, 0.0, 1.35);
    mediump float b1 = clamp(uBandsA.y, 0.0, 1.35);
    mediump float b2 = clamp(uBandsA.z, 0.0, 1.25);
    mediump float b3 = clamp(uBandsA.w, 0.0, 1.25);
    mediump float b4 = clamp(uBandsB.x, 0.0, 1.25);
    mediump float b5 = clamp(uBandsB.y, 0.0, 1.25);
    mediump float b6 = clamp(uBandsB.z, 0.0, 1.35);
    mediump float b7 = clamp(uBandsB.w, 0.0, 1.35);

    mediump float sectorE =
        lobeWeight(a,  1.5708) * b0 + // Bottom (90 deg): Sub-bass
        lobeWeight(a,  0.7854) * b1 + // Bottom-Right (45 deg): Kick punch
        lobeWeight(a,  2.3562) * b2 + // Bottom-Left (135 deg): Low-Mid groove
        lobeWeight(a,  0.0000) * b3 + // Right (0 deg): Warm Vocals
        lobeWeight(a,  3.1416) * b4 + // Left (180 deg): Lead Presence
        lobeWeight(a, -0.7854) * b5 + // Top-Right (-45 deg): Upper-Mid
        lobeWeight(a, -2.3562) * b6 + // Top-Left (-135 deg): Brilliance
        lobeWeight(a, -1.5708) * b7;  // Top (-90 deg): Air / Hi-Hats

    // High-definition closed polar harmonic undulation (quiet sections stay tight, drops expand wide)
    mediump float ripple =
        sin(a * 8.0 - ph * 1.9) * (0.002 + (b3 + b5) * 0.024) +
        cos(a * 12.0 + ph * 2.4) * (0.001 + (b6 + b7) * 0.018);

    mediump float disp = playing * (sectorE * 0.42 + loud * 0.05 + trans * 0.09) + ripple * playing * 0.70;
    mediump float peakR = clamp(0.456 + max(0.0, disp), 0.456, 0.945);

    // Primary sharp luminous outer wave contour + 4 clean nested echo contours trailing inside the crest
    mediump float ringAccum = 0.0;
    mediump float auraAccum = 0.0;
    for (int k = 0; k < 5; k++)
    {
        mediump float kf = float(k) / 4.0;
        mediump float echoR = mix(0.456, peakR, 1.0 - kf * 0.65);
        mediump float d = abs(r - echoR);
        mediump float falloff = mix(1.0, 0.25, kf);
        mediump float lineW = mix(0.0075, 0.0036, kf);
        mediump float line = smoothstep(lineW, 0.0, d) * falloff;
        mediump float glow = exp(-(d * d) / 0.00038) * 0.28 * falloff;

        ringAccum += line;
        auraAccum += glow;
    }

    // Crisp outer atmospheric halo blooming around rising crests (same effect as xSa3JIsnVhU)
    mediump float outerMask = smoothstep(0.995, 0.86, r) * smoothstep(0.42, 0.458, r);
    mediump float inBand = smoothstep(peakR + 0.055, peakR - 0.02, r);
    mediump float crestGlow = exp(-abs(r - peakR) * 14.0) * (0.04 + sectorE * 0.74 + trans * 0.40);

    mediump float intensity = (ringAccum * 1.15 + auraAccum * 0.70 + crestGlow * inBand) * outerMask;
    mediump vec3 col = neonGradient(a + ph * 0.04);
    mediump float hot = clamp(ringAccum * 0.48 + trans * 0.35 * sectorE, 0.0, 0.82);
    col = mix(col, vec3(0.95, 0.99, 1.0), hot);

    mediump float alpha = clamp(intensity, 0.0, 1.0);
    gl_FragColor = vec4(col, alpha);
}
";

        private readonly int idxBandsA;
        private readonly int idxBandsB;
        private readonly int idxAudio;

        public WaveVisualizerView(int sizePx)
        {
            Size = new Size(sizePx, sizePx);

            idxBandsA = RegisterProperty("uBandsA", new PropertyValue(new Vector4(0f, 0f, 0f, 0f)), PropertyAccessMode.Animatable);
            idxBandsB = RegisterProperty("uBandsB", new PropertyValue(new Vector4(0f, 0f, 0f, 0f)), PropertyAccessMode.Animatable);
            idxAudio = RegisterProperty("uAudio", new PropertyValue(new Vector4(0f, 0f, 0f, 0f)), PropertyAccessMode.Animatable);

            var format = new PropertyMap();
            format.Add("aPosition", new PropertyValue((int)PropertyType.Vector2));

            var vbo = new VertexBuffer(format);
            vbo.SetData(new[]
            {
                new QuadVertex { X = -0.5f, Y = -0.5f },
                new QuadVertex { X =  0.5f, Y = -0.5f },
                new QuadVertex { X = -0.5f, Y =  0.5f },
                new QuadVertex { X =  0.5f, Y =  0.5f },
            });

            var geo = new Geometry();
            geo.AddVertexBuffer(vbo);
            geo.SetType(Geometry.Type.TRIANGLE_STRIP);

            var shader = new Shader(VertexShader, FragmentShader, Shader.Hint.Value.OUTPUT_IS_TRANSPARENT);
            var renderer = new Renderer(geo, shader);
            AddRenderer(renderer);
        }

        public void SetSpectrum(
            float b0, float b1, float b2, float b3,
            float b4, float b5, float b6, float b7,
            float loudness, float transient, float phase, bool isPlaying)
        {
            SetProperty(idxBandsA, new PropertyValue(new Vector4(b0, b1, b2, b3)));
            SetProperty(idxBandsB, new PropertyValue(new Vector4(b4, b5, b6, b7)));
            SetProperty(idxAudio, new PropertyValue(new Vector4(loudness, transient, phase, isPlaying ? 1f : 0f)));
        }
    }
}
