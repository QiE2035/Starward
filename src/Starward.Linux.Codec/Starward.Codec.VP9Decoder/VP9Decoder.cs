using System.Runtime.InteropServices;

namespace Starward.Codec.VP9Decoder;

public static class VP9Decoder
{
	/// <summary>
	/// Register VP9 Decoder MFT locally for current process.
	/// </summary>
	/// <returns>HRESULT</returns>
	[DllImport("VP9DecoderMFT.dll", ExactSpelling = true)]
	public static extern int RegisterVP9DecoderLocal();

	/// <summary>
	/// Unregister VP9 Decoder MFT locally for current process.
	/// </summary>
	/// <returns>HRESULT</returns>
	[DllImport("VP9DecoderMFT.dll", ExactSpelling = true)]
	public static extern int UnregisterVP9DecoderLocal();

	/// <summary>
	/// Register Vorbis Decoder MFT locally for current process.
	/// </summary>
	/// <returns>HRESULT</returns>
	[DllImport("VP9DecoderMFT.dll", ExactSpelling = true)]
	public static extern int RegisterVorbisDecoderLocal();

	/// <summary>
	/// Unregister Vorbis Decoder MFT locally for current process.
	/// </summary>
	/// <returns>HRESULT</returns>
	[DllImport("VP9DecoderMFT.dll", ExactSpelling = true)]
	public static extern int UnregisterVorbisDecoderLocal();
}
