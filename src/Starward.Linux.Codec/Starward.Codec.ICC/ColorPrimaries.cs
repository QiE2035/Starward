using System.Numerics;

namespace Starward.Codec.ICC;

public class ColorPrimaries
{
	private const float Threshold = 0.0001f;

	private static ColorPrimaries[] DefinedColorPrimaries = new ColorPrimaries[3] { BT709, DisplayP3, BT2020 };

	public int Id { get; init; }

	public Vector2 Red { get; set; }

	public Vector2 Green { get; set; }

	public Vector2 Blue { get; set; }

	public Vector2 White { get; set; }

	public bool IsValid
	{
		get
		{
			if (Red.X > 0f && Red.Y > 0f && Green.X > 0f && Green.Y > 0f && Blue.X > 0f && Blue.Y > 0f && White.X > 0f)
			{
				return White.Y > 0f;
			}
			return false;
		}
	}

	public static ColorPrimaries BT709 => new ColorPrimaries
	{
		Id = 1,
		Red = new Vector2(0.64f, 0.33f),
		Green = new Vector2(0.3f, 0.6f),
		Blue = new Vector2(0.15f, 0.06f),
		White = new Vector2(0.3127f, 0.329f)
	};

	public static ColorPrimaries DisplayP3 => new ColorPrimaries
	{
		Id = 12,
		Red = new Vector2(0.68f, 0.32f),
		Green = new Vector2(0.265f, 0.69f),
		Blue = new Vector2(0.15f, 0.06f),
		White = new Vector2(0.3127f, 0.329f)
	};

	public static ColorPrimaries BT2020 => new ColorPrimaries
	{
		Id = 9,
		Red = new Vector2(0.708f, 0.292f),
		Green = new Vector2(0.17f, 0.797f),
		Blue = new Vector2(0.131f, 0.046f),
		White = new Vector2(0.3127f, 0.329f)
	};

	public static ColorPrimaries AdobeRGB => new ColorPrimaries
	{
		Id = 2,
		Red = new Vector2(0.64f, 0.33f),
		Green = new Vector2(0.21f, 0.71f),
		Blue = new Vector2(0.15f, 0.06f),
		White = new Vector2(0.3127f, 0.329f)
	};

	public Matrix4x4 GetRGBToXYZMatrix()
	{
		Vector3 vector = new Vector3(Red.X / Red.Y, 1f, (1f - Red.X - Red.Y) / Red.Y);
		Vector3 vector2 = new Vector3(Green.X / Green.Y, 1f, (1f - Green.X - Green.Y) / Green.Y);
		Vector3 vector3 = new Vector3(Blue.X / Blue.Y, 1f, (1f - Blue.X - Blue.Y) / Blue.Y);
		Vector3 position = new Vector3(White.X / White.Y, 1f, (1f - White.X - White.Y) / White.Y);
		Matrix4x4 result = new Matrix4x4(vector.X, vector.Y, vector.Z, 0f, vector2.X, vector2.Y, vector2.Z, 0f, vector3.X, vector3.Y, vector3.Z, 0f, 0f, 0f, 0f, 1f);
		Matrix4x4.Invert(result, out result);
		Vector3 vector4 = Vector3.Transform(position, result);
		return new Matrix4x4(vector.X * vector4.X, vector.Y * vector4.X, vector.Z * vector4.X, 0f, vector2.X * vector4.Y, vector2.Y * vector4.Y, vector2.Z * vector4.Y, 0f, vector3.X * vector4.Z, vector3.Y * vector4.Z, vector3.Z * vector4.Z, 0f, 0f, 0f, 0f, 1f);
	}

	public static Matrix4x4 GetColorTransferMatrix(ColorPrimaries from, ColorPrimaries to)
	{
		Matrix4x4 rGBToXYZMatrix = from.GetRGBToXYZMatrix();
		Matrix4x4 result = to.GetRGBToXYZMatrix();
		Matrix4x4.Invert(result, out result);
		return Matrix4x4.Multiply(rGBToXYZMatrix, result);
	}

	public bool TryGetDefinedPrimaries(out int colorPrimariesId)
	{
		colorPrimariesId = 2;
		ColorPrimaries[] definedColorPrimaries = DefinedColorPrimaries;
		foreach (ColorPrimaries colorPrimaries in definedColorPrimaries)
		{
			if ((Red - colorPrimaries.Red).Length() <= 0.0001f && (Green - colorPrimaries.Green).Length() <= 0.0001f && (Blue - colorPrimaries.Blue).Length() <= 0.0001f && (White - colorPrimaries.White).Length() <= 0.0001f)
			{
				colorPrimariesId = colorPrimaries.Id;
				return true;
			}
		}
		return false;
	}
}
