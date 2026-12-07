using System;
using System.CodeDom.Compiler;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Starward.Codec.ICC;

public static class ICCHelper
{
	private record struct cmsHPROFILE : IDisposable
	{
		private nint ptr;

		public bool IsNull => ptr == IntPtr.Zero;

		public static implicit operator nint(cmsHPROFILE value)
		{
			return value.ptr;
		}

		public static implicit operator cmsHPROFILE(nint value)
		{
			return new cmsHPROFILE
			{
				ptr = value
			};
		}

		public void Dispose()
		{
			cmsCloseProfile(this);
		}
	}

	private record struct cmsToneCurve : IDisposable
	{
		private nint ptr;

		public bool IsNull => ptr == IntPtr.Zero;

		public static implicit operator nint(cmsToneCurve value)
		{
			return value.ptr;
		}

		public static implicit operator cmsToneCurve(nint value)
		{
			return new cmsToneCurve
			{
				ptr = value
			};
		}

		public void Dispose()
		{
			cmsFreeToneCurve(this);
		}
	}

	private const string DllName = "lcms2";

	private static Matrix4x4 Bradford = new Matrix4x4(0.8951f, -0.7502f, 0.0389f, 0f, 0.2664f, 1.7135f, -0.0685f, 0f, -0.1614f, 0.0367f, 1.0296f, 0f, 0f, 0f, 0f, 1f);

	private static Matrix4x4 Bradford_Invert = new Matrix4x4(0.9869929f, 0.4323053f, -0.0085287f, 0f, -0.1470543f, 0.5183603f, 0.0400428f, 0f, 0.1599627f, 0.0492912f, 0.9684867f, 0f, 0f, 0f, 0f, 1f);

	private static Vector2 xy_D65 = new Vector2(0.3127f, 0.329f);

	private static Vector3 XYZ_D50 = new Vector3(0.9642f, 1f, 0.8251f);

	public unsafe static ColorPrimaries GetColorPrimariesFromIccData(ReadOnlySpan<byte> bytes)
	{
		ColorPrimaries colorPrimaries = new ColorPrimaries();
		fixed (byte* memPtr = bytes)
		{
			using cmsHPROFILE hProfile = cmsOpenProfileFromMem((nint)memPtr, (uint)bytes.Length);
			if (hProfile.IsNull)
			{
				throw new Exception("Failed to open ICC profile from memory.");
			}
			cmsCIEXYZ* ptr = (cmsCIEXYZ*)cmsReadTag(hProfile, cmsTagSignature.cmsSigChromaticAdaptationTag);
			Matrix4x4 result = Matrix4x4.Identity;
			if (ptr != null)
			{
				result = new Matrix4x4((float)ptr->X, (float)ptr[1].X, (float)ptr[2].X, 0f, (float)ptr->Y, (float)ptr[1].Y, (float)ptr[2].Y, 0f, (float)ptr->Z, (float)ptr[1].Z, (float)ptr[2].Z, 0f, 0f, 0f, 0f, 1f);
				Matrix4x4.Invert(result, out result);
			}
			cmsCIEXYZ* ptr2 = (cmsCIEXYZ*)cmsReadTag(hProfile, cmsTagSignature.cmsSigMediaWhitePointTag);
			if (ptr2 != null)
			{
				Vector3 position = new Vector3((float)ptr2->X, (float)ptr2->Y, (float)ptr2->Z);
				position = Vector3.Transform(position, result);
				double num = position.X + position.Y + position.Z;
				colorPrimaries.White = new Vector2((float)((double)position.X / num), (float)((double)position.Y / num));
			}
			cmsCIExyYTRIPLE* ptr3 = (cmsCIExyYTRIPLE*)cmsReadTag(hProfile, cmsTagSignature.cmsSigChromaticityTag);
			if (ptr3 != null)
			{
				colorPrimaries.Red = new Vector2((float)ptr3->Red.x, (float)ptr3->Red.y);
				colorPrimaries.Green = new Vector2((float)ptr3->Green.x, (float)ptr3->Green.y);
				colorPrimaries.Blue = new Vector2((float)ptr3->Blue.x, (float)ptr3->Blue.y);
			}
			else
			{
				cmsCIEXYZ* ptr4 = (cmsCIEXYZ*)cmsReadTag(hProfile, cmsTagSignature.cmsSigRedColorantTag);
				if (ptr4 != null)
				{
					Vector3 position2 = new Vector3((float)ptr4->X, (float)ptr4->Y, (float)ptr4->Z);
					position2 = Vector3.Transform(position2, result);
					colorPrimaries.Red = new Vector2(position2.X / (position2.X + position2.Y + position2.Z), position2.Y / (position2.X + position2.Y + position2.Z));
				}
				cmsCIEXYZ* ptr5 = (cmsCIEXYZ*)cmsReadTag(hProfile, cmsTagSignature.cmsSigGreenColorantTag);
				if (ptr5 != null)
				{
					Vector3 position3 = new Vector3((float)ptr5->X, (float)ptr5->Y, (float)ptr5->Z);
					position3 = Vector3.Transform(position3, result);
					colorPrimaries.Green = new Vector2(position3.X / (position3.X + position3.Y + position3.Z), position3.Y / (position3.X + position3.Y + position3.Z));
				}
				cmsCIEXYZ* ptr6 = (cmsCIEXYZ*)cmsReadTag(hProfile, cmsTagSignature.cmsSigBlueColorantTag);
				if (ptr6 != null)
				{
					Vector3 position4 = new Vector3((float)ptr6->X, (float)ptr6->Y, (float)ptr6->Z);
					position4 = Vector3.Transform(position4, result);
					colorPrimaries.Blue = new Vector2(position4.X / (position4.X + position4.Y + position4.Z), position4.Y / (position4.X + position4.Y + position4.Z));
				}
			}
		}
		return colorPrimaries;
	}

	public unsafe static byte[] CreateSRGBIccData()
	{
		using cmsHPROFILE hProfile = cmsCreate_sRGBProfile();
		if (hProfile.IsNull)
		{
			throw new Exception("Failed to create sRGB ICC profile.");
		}
		uint BytesNeeded = 0u;
		if ((bool)cmsSaveProfileToMem(hProfile, IntPtr.Zero, ref BytesNeeded))
		{
			byte[] array = new byte[BytesNeeded];
			fixed (byte* memPtr = array)
			{
				if ((bool)cmsSaveProfileToMem(hProfile, (nint)memPtr, ref BytesNeeded))
				{
					return array;
				}
			}
		}
		throw new Exception("Failed to save sRGB ICC profile to memory.");
	}

	public unsafe static byte[] CreateIccData(ColorPrimaries colorPrimaries)
	{
		if (colorPrimaries.Id == 1)
		{
			return CreateSRGBIccData();
		}
		cmsCIExyY cmsCIExyY2 = new cmsCIExyY
		{
			x = colorPrimaries.White.X,
			y = colorPrimaries.White.Y,
			Y = 1.0
		};
		cmsCIExyYTRIPLE cmsCIExyYTRIPLE2 = new cmsCIExyYTRIPLE
		{
			Red = new cmsCIExyY
			{
				x = colorPrimaries.Red.X,
				y = colorPrimaries.Red.Y,
				Y = 1.0
			},
			Green = new cmsCIExyY
			{
				x = colorPrimaries.Green.X,
				y = colorPrimaries.Green.Y,
				Y = 1.0
			},
			Blue = new cmsCIExyY
			{
				x = colorPrimaries.Blue.X,
				y = colorPrimaries.Blue.Y,
				Y = 1.0
			}
		};
		using cmsToneCurve cmsToneCurve2 = cmsBuildParametricToneCurve(IntPtr.Zero, 4, new double[5] { 2.4, 0.9478672985781991, 0.05213270142180095, 0.07739938080495357, 0.04045 });
		using cmsHPROFILE hProfile = cmsCreateRGBProfile(&cmsCIExyY2, &cmsCIExyYTRIPLE2, new nint[3]
		{
			(nint)cmsToneCurve2,
			(nint)cmsToneCurve2,
			(nint)cmsToneCurve2
		});
		uint BytesNeeded = 0u;
		if ((bool)cmsSaveProfileToMem(hProfile, IntPtr.Zero, ref BytesNeeded))
		{
			byte[] array = new byte[BytesNeeded];
			fixed (byte* memPtr = array)
			{
				if ((bool)cmsSaveProfileToMem(hProfile, (nint)memPtr, ref BytesNeeded))
				{
					return array;
				}
			}
		}
		throw new Exception("Failed to save ICC profile to memory.");
	}

	[DllImport("lcms2", ExactSpelling = true)]
	private static extern cmsHPROFILE cmsOpenProfileFromMem(nint memPtr, uint size);

	[DllImport("lcms2", ExactSpelling = true)]
	private static extern cmsBool cmsCloseProfile(cmsHPROFILE hPROFILE);

	[DllImport("lcms2", ExactSpelling = true)]
	private unsafe static extern void* cmsReadTag(cmsHPROFILE hProfile, cmsTagSignature sig);

	[DllImport("lcms2", ExactSpelling = true)]
	private unsafe static extern cmsBool cmsWriteTag(cmsHPROFILE hProfile, cmsTagSignature sig, void* data);

	[DllImport("lcms2", ExactSpelling = true)]
	private static extern cmsHPROFILE cmsCreate_sRGBProfile();

	[SkipLocalsInit]
	private unsafe static cmsBool cmsSaveProfileToMem(cmsHPROFILE hProfile, nint MemPtr, ref uint BytesNeeded)
	{
		cmsBool result;
		fixed (uint* _BytesNeeded_native = &BytesNeeded)
		{
			result = __PInvoke(hProfile, MemPtr, _BytesNeeded_native);
		}
		return result;
		[DllImport("lcms2", EntryPoint = "cmsSaveProfileToMem", ExactSpelling = true)]
		unsafe static extern cmsBool __PInvoke(cmsHPROFILE __hProfile_native, nint __MemPtr_native, uint* __BytesNeeded_native);
	}

	[SkipLocalsInit]
	private unsafe static cmsToneCurve cmsBuildParametricToneCurve(nint ContextID, int Type, double[] Params)
	{
		cmsToneCurve result;
		fixed (double* ptr = &ArrayMarshaller<double, double>.ManagedToUnmanagedIn.GetPinnableReference(Params))
		{
			void* _Params_native = ptr;
			result = __PInvoke(ContextID, Type, (double*)_Params_native);
		}
		return result;
		[DllImport("lcms2", EntryPoint = "cmsBuildParametricToneCurve", ExactSpelling = true)]
		unsafe static extern cmsToneCurve __PInvoke(nint __ContextID_native, int __Type_native, double* __Params_native);
	}

	[DllImport("lcms2", ExactSpelling = true)]
	private static extern void cmsFreeToneCurve(cmsToneCurve Curve);

	[SkipLocalsInit]
	private unsafe static cmsHPROFILE cmsCreateRGBProfile(cmsCIExyY* WhitePoint, cmsCIExyYTRIPLE* Primaries, [MarshalAs(UnmanagedType.LPArray, SizeConst = 3)] nint[] TransferFunction)
	{
		cmsHPROFILE result;
		fixed (nint* ptr = &ArrayMarshaller<nint, nint>.ManagedToUnmanagedIn.GetPinnableReference(TransferFunction))
		{
			void* _TransferFunction_native = ptr;
			result = __PInvoke(WhitePoint, Primaries, (nint*)_TransferFunction_native);
		}
		return result;
		[DllImport("lcms2", EntryPoint = "cmsCreateRGBProfile", ExactSpelling = true)]
		unsafe static extern cmsHPROFILE __PInvoke(cmsCIExyY* __WhitePoint_native, cmsCIExyYTRIPLE* __Primaries_native, nint* __TransferFunction_native);
	}
}
