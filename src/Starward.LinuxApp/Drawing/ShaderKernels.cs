// ShaderKernels: the pixel maths behind PixelShaderEffect<T>, mirrored from upstream's HLSL shaders.
//
// Responsible for: executing the five D2D pixel shaders upstream's colour code declares — PQ OETF,
//                  sRGB EOTF/OETF, the UltraHDR pixel gain and the gain map — as C# per-pixel work.
//                  ComputeSharp compiles shaders to HLSL for Direct2D and its D2D.GetInput cannot run
//                  outside that pipeline, so the bodies are mirrored here, not executed.
// Not responsible for: arbitrary HLSL. A shader type that is not in the table passes its first
//                      source through, which keeps colour transforms from corrupting output.
// Update when: a shader type is added or an upstream shader body changes.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SkiaSharp;
using Windows.Graphics.Effects;

namespace Microsoft.Graphics.Canvas.Effects;

internal static class ShaderKernels
{
    private const float UltraHdrOffset = 0.015625f;

    private static readonly HashSet<string> Reported = new();

    public static int InputCount(Type shaderType)
    {
        // ComputeSharp's [D2DInputCount(n)] is read by name: the attribute type lives in a package
        // only the upstream spike references, and this compat layer compiles in every build.
        foreach (var attribute in shaderType.GetCustomAttributes(inherit: false))
        {
            if (attribute.GetType().Name == "D2DInputCountAttribute")
            {
                var property = attribute.GetType().GetProperty("InputCount");
                if (property?.GetValue(attribute) is int count)
                {
                    return count;
                }
            }
        }
        return 1;
    }

    public static SKImage Render(string name, IList<IGraphicsEffectSource?> sources, float[] args)
    {
        var inputs = new List<SKBitmap>();
        try
        {
            foreach (var source in sources)
            {
                if (source is not null)
                {
                    inputs.Add(EffectRender.ToBitmap(source));
                }
            }

            if (inputs.Count == 0)
            {
                using var empty = EffectRender.CreateBitmap(1, 1);
                return ToImage(empty);
            }

            SKBitmap first = inputs[0];
            using var output = EffectRender.CreateBitmap(first.Width, first.Height);

            for (int y = 0; y < output.Height; y++)
            {
                for (int x = 0; x < output.Width; x++)
                {
                    output.SetPixel(x, y, Sample(name, inputs, args, x, y));
                }
            }

            return ToImage(output);
        }
        finally
        {
            foreach (var input in inputs)
            {
                input.Dispose();
            }
        }
    }

    private static SKImage ToImage(SKBitmap bitmap) => SKImage.FromPixelCopy(bitmap.Info, bitmap.GetPixels());

    private static SKColor Sample(string name, IReadOnlyList<SKBitmap> inputs, float[] args, int x, int y)
    {
        SKColor C(int index)
        {
            SKBitmap bitmap = inputs[Math.Min(index, inputs.Count - 1)];
            return bitmap.GetPixel(Math.Min(x, bitmap.Width - 1), Math.Min(y, bitmap.Height - 1));
        }

        switch (name)
        {
            case "PQOETFShader":
            {
                const float c1 = 107f / 128f, c2 = 2413f / 128f, c3 = 2392f / 128f, m = 2523f / 32f, n = 1305f / 8192f;
                float maxLevel = args.Length > 0 && args[0] > 0 ? args[0] : 10000f;
                SKColor c = C(0);
                return new SKColor(
                    Pq(c.Red / 255f / maxLevel), Pq(c.Green / 255f / maxLevel), Pq(c.Blue / 255f / maxLevel), c.Alpha);

                byte Pq(float value)
                {
                    float rgb = MathF.Abs(value);
                    float v1 = c1 + c2 * MathF.Pow(rgb, n);
                    float v2 = 1f + c3 * MathF.Pow(rgb, n);
                    return ToByte(Math.Clamp(MathF.Pow(v1 / v2, m), 0f, 1f));
                }
            }

            case "SrgbEOTFShader":
            {
                SKColor c = C(0);
                return new SKColor(SrgbEotf(c.Red), SrgbEotf(c.Green), SrgbEotf(c.Blue), c.Alpha);

                static byte SrgbEotf(byte value)
                {
                    float rgb = value / 255f;
                    float low = rgb <= 0.04045f ? 1f : 0f;
                    float high = MathF.Pow(MathF.Abs((rgb + 0.055f) / 1.055f), 2.4f);
                    float linear = rgb / 12.92f;
                    return ToByte(high + (linear - high) * low);
                }
            }

            case "SrgbOETFShader":
            {
                SKColor c = C(0);
                return new SKColor(SrgbOetf(c.Red), SrgbOetf(c.Green), SrgbOetf(c.Blue), c.Alpha);

                static byte SrgbOetf(byte value)
                {
                    float rgb = value / 255f;
                    float low = rgb <= 0.0031308f ? 1f : 0f;
                    float high = 1.055f * MathF.Pow(MathF.Abs(rgb), 1f / 2.4f) - 0.055f;
                    float linear = rgb * 12.92f;
                    return ToByte(high + (linear - high) * low);
                }
            }

            case "UhdrPixelGainShader":
            {
                SKColor sdr = C(0);
                SKColor hdr = C(1);
                return new SKColor(
                    ToByte(Math.Clamp(Gain(sdr.Red, hdr.Red), 0f, 1f)),
                    ToByte(Math.Clamp(Gain(sdr.Green, hdr.Green), 0f, 1f)),
                    ToByte(Math.Clamp(Gain(sdr.Blue, hdr.Blue), 0f, 1f)),
                    sdr.Alpha);

                static float Gain(byte sdr, byte hdr) =>
                    (MathF.Max(hdr / 255f, 0f) + UltraHdrOffset) / (MathF.Max(sdr / 255f, 0f) + UltraHdrOffset);
            }

            case "UhdrGainmapShader":
            {
                SKColor gain = C(0);
                float minR = args.Length > 0 ? args[0] : 0f, minG = args.Length > 1 ? args[1] : 0f, minB = args.Length > 2 ? args[2] : 0f;
                float maxR = args.Length > 3 ? args[3] : 1f, maxG = args.Length > 4 ? args[4] : 1f, maxB = args.Length > 5 ? args[5] : 1f;
                return new SKColor(
                    LogGain(gain.Red, minR, maxR), LogGain(gain.Green, minG, maxG), LogGain(gain.Blue, minB, maxB), gain.Alpha);

                static byte LogGain(byte value, float min, float max)
                {
                    float range = max - min;
                    if (MathF.Abs(range) < float.Epsilon)
                    {
                        return value;
                    }
                    float log2 = MathF.Log2(MathF.Max(value / 255f, 1e-6f));
                    return ToByte(Math.Clamp((log2 - min) / range, 0f, 1f));
                }
            }

            default:
            {
                if (Reported.Add(name))
                {
                    System.Diagnostics.Debug.WriteLine($"[shader] {name} has no mirrored kernel; passing the first source through.");
                }
                return C(0);
            }
        }
    }

    private static byte ToByte(float value) => EffectRender.ToByte(value);

}
