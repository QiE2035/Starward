namespace Starward.Codec.AVIF;

internal static class avifExceptionExtension
{
	public static void ThrowIfFailed(this avifResult result, string? message = null)
	{
		avifException.ThrowIfFailed(result, message);
	}
}
