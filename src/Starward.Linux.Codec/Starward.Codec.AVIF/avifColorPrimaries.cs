namespace Starward.Codec.AVIF;

public enum avifColorPrimaries : ushort
{
	/// <summary>
	/// This is actually reserved, but libavif uses it as a sentinel value.
	/// </summary>
	Unknown = 0,
	BT709 = 1,
	SRGB = BT709,
	IEC61966_2_4 = BT709,
	Unspecified = 2,
	BT470M = 4,
	BT470BG = 5,
	BT601 = 6,
	SMPTE240 = 7,
	GenericFilm = 8,
	BT2020 = 9,
	BT2100 = BT2020,
	XYZ = 10,
	SMPTE431 = 11,
	SMPTE432 = 12,
	DCI_P3 = SMPTE432,
	EBU3213 = 22
}
