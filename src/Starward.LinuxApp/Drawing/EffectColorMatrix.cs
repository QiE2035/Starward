// EffectColorMatrix: the colour matrix our Win2D replacement effects take.
//
// Responsible for: standing in for Win2D's Matrix5x4, which Uno declares but keeps internal;
//                  upstream files alias it through "#if STARWARD_LINUX using Matrix5x4 = ...".
// Not responsible for: applying the matrix — ColorMatrixEffect does that with SKColorFilter.
// Update when: a shader needs a term this struct does not carry.

namespace Starward.Linux.Drawing;

/// <summary>A 5x4 colour matrix: four output channels built from RGBA plus a constant term.</summary>
public struct EffectColorMatrix
{
    public float M11, M12, M13, M14;
    public float M21, M22, M23, M24;
    public float M31, M32, M33, M34;
    public float M41, M42, M43, M44;
    public float M51, M52, M53, M54;

    public EffectColorMatrix(
        float m11, float m12, float m13, float m14,
        float m21, float m22, float m23, float m24,
        float m31, float m32, float m33, float m34,
        float m41, float m42, float m43, float m44,
        float m51, float m52, float m53, float m54)
    {
        M11 = m11; M12 = m12; M13 = m13; M14 = m14;
        M21 = m21; M22 = m22; M23 = m23; M24 = m24;
        M31 = m31; M32 = m32; M33 = m33; M34 = m34;
        M41 = m41; M42 = m42; M43 = m43; M44 = m44;
        M51 = m51; M52 = m52; M53 = m53; M54 = m54;
    }

    /// <summary>Flattens to the 4x5 layout Skia's colour filter wants; the fifth column is the constant.</summary>
    public float[] ToColorMatrix() =>
    [
        M11, M12, M13, M14, M51,
        M21, M22, M23, M24, M52,
        M31, M32, M33, M34, M53,
        M41, M42, M43, M44, M54,
    ];

    /// <summary>Win2D hands effects a Matrix5x4; upstream passes it straight to our effects.</summary>
    public static implicit operator EffectColorMatrix(global::Microsoft.Graphics.Canvas.Effects.Matrix5x4 value) =>
        new(
            value.M11, value.M12, value.M13, value.M14,
            value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34,
            value.M41, value.M42, value.M43, value.M44,
            value.M51, value.M52, value.M53, value.M54);

}
