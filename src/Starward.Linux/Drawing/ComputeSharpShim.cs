// ComputeSharpShim: the slice of the ComputeSharp surface upstream's pixel shaders are written in.
//
// Responsible for: the HLSL vector types (float2/float3/float4), the Hlsl intrinsics the colour
//                  shaders call, and the D2D1 shader attributes — enough for upstream's shader
//                  structs to compile and describe themselves.
// Not responsible for: running HLSL. ComputeSharp lowers these structs to Direct2D shaders, which
//                  Linux has no equivalent of; the same maths is mirrored in ShaderKernels and the
//                  attributes are only read for their [D2DInputCount] value.
// Update when: an upstream shader uses a type or intrinsic not mirrored here.

using System;
using System.Runtime.CompilerServices;

namespace ComputeSharp
{
    /// <summary>Two-component HLSL vector.</summary>
    public struct float2
    {
        public float X;
        public float Y;

        public float2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static float2 operator *(float2 value, float scalar) => new(value.X * scalar, value.Y * scalar);
        public static float2 operator *(float scalar, float2 value) => value * scalar;
        public static float2 operator +(float2 left, float2 right) => new(left.X + right.X, left.Y + right.Y);
        public static float2 operator +(float2 value, float scalar) => new(value.X + scalar, value.Y + scalar);
        public static float2 operator +(float scalar, float2 value) => value + scalar;
        public static float2 operator -(float2 value, float scalar) => new(value.X - scalar, value.Y - scalar);
        public static float2 operator -(float scalar, float2 value) => new(scalar - value.X, scalar - value.Y);
        public static float2 operator -(float2 value) => new(-value.X, -value.Y);
        public static float2 operator /(float2 left, float2 right) => new(left.X / right.X, left.Y / right.Y);
        public static float2 operator /(float scalar, float2 value) => new(scalar / value.X, scalar / value.Y);
    }


    /// <summary>Three-component HLSL vector.</summary>
    public struct float3
    {
        public float X;
        public float Y;
        public float Z;

        public float3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float3(float value) : this(value, value, value)
        {
        }

        /// <summary>HLSL vectors are indexable; upstream reads <c>float3[0]</c> when unpacking metadata.</summary>
        public float this[int index]
        {
            readonly get => index switch { 0 => X, 1 => Y, 2 => Z, _ => throw new IndexOutOfRangeException() };
            set
            {
                switch (index)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    case 2: Z = value; break;
                    default: throw new IndexOutOfRangeException();
                }
            }
        }

        /// <summary>HLSL colour aliases; shaders read <c>.r/.g/.b</c> instead of <c>.x/.y/.z</c>.</summary>
        public float R { readonly get => X; set => X = value; }
        public float G { readonly get => Y; set => Y = value; }
        public float B { readonly get => Z; set => Z = value; }

        public static float3 operator *(float3 value, float scalar) => new(value.X * scalar, value.Y * scalar, value.Z * scalar);
        public static float3 operator *(float scalar, float3 value) => value * scalar;
        public static float3 operator *(float3 left, float3 right) => new(left.X * right.X, left.Y * right.Y, left.Z * right.Z);
        public static float3 operator +(float3 left, float3 right) => new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
        public static float3 operator -(float3 left, float3 right) => new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
        public static float3 operator /(float3 value, float scalar) => new(value.X / scalar, value.Y / scalar, value.Z / scalar);
        public static float3 operator +(float3 value, float scalar) => new(value.X + scalar, value.Y + scalar, value.Z + scalar);
        public static float3 operator +(float scalar, float3 value) => value + scalar;
        public static float3 operator -(float3 value, float scalar) => new(value.X - scalar, value.Y - scalar, value.Z - scalar);
        public static float3 operator -(float scalar, float3 value) => new(scalar - value.X, scalar - value.Y, scalar - value.Z);
        public static float3 operator -(float3 value) => new(-value.X, -value.Y, -value.Z);
        public static float3 operator /(float3 left, float3 right) => new(left.X / right.X, left.Y / right.Y, left.Z / right.Z);
        public static float3 operator /(float scalar, float3 value) => new(scalar / value.X, scalar / value.Y, scalar / value.Z);
    }


    /// <summary>Four-component HLSL vector.</summary>
    public struct float4
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public float4(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public float4(float3 rgb, float a) : this(rgb.X, rgb.Y, rgb.Z, a)
        {
        }

        public float4(float value) : this(value, value, value, value)
        {
        }

        /// <summary>HLSL colour aliases.</summary>
        public float R { readonly get => X; set => X = value; }
        public float G { readonly get => Y; set => Y = value; }
        public float B { readonly get => Z; set => Z = value; }

        public float3 RGB
        {
            readonly get => new(X, Y, Z);
            set
            {
                X = value.X;
                Y = value.Y;
                Z = value.Z;
            }
        }

        public float A
        {
            readonly get => W;
            set => W = value;
        }

        public static float4 operator *(float4 value, float scalar) => new(value.X * scalar, value.Y * scalar, value.Z * scalar, value.W * scalar);
        public static float4 operator *(float scalar, float4 value) => value * scalar;
        public static float4 operator +(float4 left, float4 right) => new(left.X + right.X, left.Y + right.Y, left.Z + right.Z, left.W + right.W);
        public static float4 operator -(float4 left, float4 right) => new(left.X - right.X, left.Y - right.Y, left.Z - right.Z, left.W - right.W);
        public static float4 operator /(float4 value, float scalar) => new(value.X / scalar, value.Y / scalar, value.Z / scalar, value.W / scalar);
        public static float4 operator +(float4 value, float scalar) => new(value.X + scalar, value.Y + scalar, value.Z + scalar, value.W + scalar);
        public static float4 operator +(float scalar, float4 value) => value + scalar;
        public static float4 operator -(float4 value, float scalar) => new(value.X - scalar, value.Y - scalar, value.Z - scalar, value.W - scalar);
        public static float4 operator -(float scalar, float4 value) => new(scalar - value.X, scalar - value.Y, scalar - value.Z, scalar - value.W);
        public static float4 operator -(float4 value) => new(-value.X, -value.Y, -value.Z, -value.W);
        public static float4 operator /(float4 left, float4 right) => new(left.X / right.X, left.Y / right.Y, left.Z / right.Z, left.W / right.W);
        public static float4 operator /(float scalar, float4 value) => new(scalar / value.X, scalar / value.Y, scalar / value.Z, scalar / value.W);
    }


    /// <summary>The HLSL intrinsics the colour shaders use, evaluated in C#.</summary>
    public static class Hlsl
    {
        public static float Abs(float value) => MathF.Abs(value);
        public static float3 Abs(float3 value) => new(MathF.Abs(value.X), MathF.Abs(value.Y), MathF.Abs(value.Z));
        public static float4 Abs(float4 value) => new(MathF.Abs(value.X), MathF.Abs(value.Y), MathF.Abs(value.Z), MathF.Abs(value.W));

        public static float Lerp(float from, float to, float amount) => from + ((to - from) * amount);
        public static float3 Lerp(float3 from, float3 to, float3 amount) => new(
            from.X + ((to.X - from.X) * amount.X),
            from.Y + ((to.Y - from.Y) * amount.Y),
            from.Z + ((to.Z - from.Z) * amount.Z));
        public static float3 Lerp(float3 from, float3 to, float amount) => Lerp(from, to, new float3(amount));
        public static float4 Lerp(float4 from, float4 to, float4 amount) => new(
            from.X + ((to.X - from.X) * amount.X),
            from.Y + ((to.Y - from.Y) * amount.Y),
            from.Z + ((to.Z - from.Z) * amount.Z),
            from.W + ((to.W - from.W) * amount.W));

        public static float Max(float left, float right) => MathF.Max(left, right);
        public static float3 Max(float3 left, float3 right) => new(MathF.Max(left.X, right.X), MathF.Max(left.Y, right.Y), MathF.Max(left.Z, right.Z));
        public static float3 Max(float3 value, float scalar) => new(MathF.Max(value.X, scalar), MathF.Max(value.Y, scalar), MathF.Max(value.Z, scalar));
        public static float4 Max(float4 value, float scalar) => new(MathF.Max(value.X, scalar), MathF.Max(value.Y, scalar), MathF.Max(value.Z, scalar), MathF.Max(value.W, scalar));

        public static float Pow(float value, float power) => MathF.Pow(value, power);
        public static float3 Pow(float3 value, float power) => new(MathF.Pow(value.X, power), MathF.Pow(value.Y, power), MathF.Pow(value.Z, power));

        public static float Log(float value) => MathF.Log(value);
        public static float Log2(float value) => MathF.Log2(value);
        public static float3 Log2(float3 value) => new(MathF.Log2(value.X), MathF.Log2(value.Y), MathF.Log2(value.Z));
        public static float4 Log2(float4 value) => new(MathF.Log2(value.X), MathF.Log2(value.Y), MathF.Log2(value.Z), MathF.Log2(value.W));
        public static float Exp(float value) => MathF.Exp(value);
        public static float3 Exp(float3 value) => new(MathF.Exp(value.X), MathF.Exp(value.Y), MathF.Exp(value.Z));
        public static float Exp2(float value) => MathF.Pow(2, value);
        public static float3 Exp2(float3 value) => new(MathF.Pow(2, value.X), MathF.Pow(2, value.Y), MathF.Pow(2, value.Z));

        public static float3 Log(float3 value) => new(MathF.Log(value.X), MathF.Log(value.Y), MathF.Log(value.Z));

        public static float Saturate(float value) => Math.Clamp(value, 0f, 1f);
        public static float3 Saturate(float3 value) => new(Math.Clamp(value.X, 0f, 1f), Math.Clamp(value.Y, 0f, 1f), Math.Clamp(value.Z, 0f, 1f));

        public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static float3 Clamp(float3 value, float min, float max) => new(
            Math.Clamp(value.X, min, max), Math.Clamp(value.Y, min, max), Math.Clamp(value.Z, min, max));

        public static float Step(float threshold, float value) => value < threshold ? 0f : 1f;
        public static float3 Step(float3 threshold, float3 value) => new(
            value.X < threshold.X ? 0f : 1f,
            value.Y < threshold.Y ? 0f : 1f,
            value.Z < threshold.Z ? 0f : 1f);
        public static float3 Step(float3 value, float threshold) => new(
            threshold < value.X ? 0f : 1f,
            threshold < value.Y ? 0f : 1f,
            threshold < value.Z ? 0f : 1f);
    }
}

namespace ComputeSharp.D2D1
{
    /// <summary>A Direct2D pixel shader. Upstream's shaders implement this so the package can compile them.</summary>
    public interface ID2D1PixelShader
    {
    }

    /// <summary>The shader profile a shader is compiled for.</summary>
    public enum D2D1ShaderProfile
    {
        PixelShader40 = 0,
        PixelShader41 = 1,
        PixelShader50 = 2,
    }

    /// <summary>HLSL input access. Only valid inside a real Direct2D pipeline, which Linux never has.</summary>
    public static class D2D
    {
        public static float4 GetInput(int index) =>
            throw new InvalidOperationException($"D2D.GetInput({index}) is only available inside a Direct2D pipeline.");

        public static float2 GetInputPosition() =>
            throw new InvalidOperationException("D2D.GetInputPosition() is only available inside a Direct2D pipeline.");
    }

    /// <summary>Declares how many input textures a shader reads.</summary>
    [AttributeUsage(AttributeTargets.Struct)]
    public sealed class D2DInputCountAttribute : Attribute
    {
        public D2DInputCountAttribute(int inputCount) => InputCount = inputCount;

        public int InputCount { get; }
    }

    /// <summary>Declares an input as a simple texture sample.</summary>
    [AttributeUsage(AttributeTargets.Struct)]
    public sealed class D2DInputSimpleAttribute : Attribute
    {
        public D2DInputSimpleAttribute(int index) => Index = index;

        public int Index { get; }
    }

    /// <summary>Declares the shader profile.</summary>
    [AttributeUsage(AttributeTargets.Struct)]
    public sealed class D2DShaderProfileAttribute : Attribute
    {
        public D2DShaderProfileAttribute(D2D1ShaderProfile shaderProfile) => ShaderProfile = shaderProfile;

        public D2D1ShaderProfile ShaderProfile { get; }
    }

    /// <summary>Marks a shader whose descriptor the generator emits; there is no generator here.</summary>
    [AttributeUsage(AttributeTargets.Struct)]
    public sealed class D2DGeneratedPixelShaderDescriptorAttribute : Attribute
    {
    }
}
