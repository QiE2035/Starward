namespace Starward.Codec.AVIF;

/// <summary>
/// This function should return a block of memory that *must* remain valid until another read call to
/// this avifIO struct is made (reusing a read buffer is acceptable/expected).
/// <para />
/// <list type="bullet">
/// <item>If offset exceeds the size of the content (past EOF), return AVIF_RESULT_IO_ERROR.</item>
/// <item>If offset is *exactly* at EOF, provide a 0-byte buffer and return AVIF_RESULT_OK.</item>
/// <item>If (offset+size) exceeds the contents' size, it must truncate the range to provide all bytes from the offset to EOF.</item>
/// <item>If the range is unavailable yet (due to network conditions or any other reason), return AVIF_RESULT_WAITING_ON_IO.</item>
/// <item>Otherwise, provide the range and return AVIF_RESULT_OK.</item>
/// </list>
/// </summary>
/// <param name="io"></param>
/// <param name="readFlags"></param>
/// <param name="offset"></param>
/// <param name="size"></param>
/// <param name="outData"></param>
/// <returns></returns>
public unsafe delegate avifResult avifIOReadFunc(avifIO* io, uint readFlags, ulong offset, nuint size, avifROData* outData);
