namespace Starward.Codec.AVIF;

public struct avifIO
{
	public avifIODestroyFunc destroy;

	public avifIOReadFunc read;

	public avifIOWriteFunc write;

	public ulong sizeHint;

	public avifBool persistent;

	public unsafe void* data;
}
