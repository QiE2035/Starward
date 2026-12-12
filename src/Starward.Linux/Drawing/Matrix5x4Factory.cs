// Matrix5x4Factory: builds the colour matrix upstream needs where Win2D's type has no usable constructor.
//
// Responsible for: turning twenty floats into an EffectColorMatrix. Uno's packaged Win2D declares
//                  Matrix5x4 without Win2D's 20-argument constructor, and upstream aliases Matrix5x4 to
//                  EffectColorMatrix under `#if STARWARD_LINUX` — so this factory returns that type and
//                  the port does not need a Win2D reference at all.
// Not responsible for: applying the matrix (ColorMatrixEffect does that).
// Update when: the packaged type regains a public constructor, at which point this file goes away.

namespace Starward.Linux.Drawing;

/// <summary>Field-wise construction of <see cref="EffectColorMatrix"/>.</summary>
public static class Matrix5x4Factory
{
    public static EffectColorMatrix Create(
        float m11, float m12, float m13, float m14,
        float m21, float m22, float m23, float m24,
        float m31, float m32, float m33, float m34,
        float m41, float m42, float m43, float m44,
        float m51, float m52, float m53, float m54) => new()
        {
            M11 = m11, M12 = m12, M13 = m13, M14 = m14,
            M21 = m21, M22 = m22, M23 = m23, M24 = m24,
            M31 = m31, M32 = m32, M33 = m33, M34 = m34,
            M41 = m41, M42 = m42, M43 = m43, M44 = m44,
            M51 = m51, M52 = m52, M53 = m53, M54 = m54,
        };
}
