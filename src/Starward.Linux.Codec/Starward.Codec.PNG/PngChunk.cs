using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Starward.Codec.PNG;

public class PngChunk
{
	public int ChunkLength { get; init; }

	public PngChunkType Type { get; init; }

	public uint CRC32 { get; private set; }

	public Memory<byte> ChunkData { get; init; }

	public int ContentLength => ChunkLength - 12;

	public Span<byte> ContentData
	{
		get
		{
			Span<byte> span = ChunkData.Span;
			return span.Slice(8, span.Length - 4 - 8);
		}
	}

	public PngChunk(Memory<byte> chunkData)
	{
		if (chunkData.Length < 12)
		{
			throw new ArgumentOutOfRangeException("chunkData", "Chunk data must be at least 12 bytes long.");
		}
		ChunkData = chunkData;
		ChunkLength = chunkData.Length;
		Type = chunkData.Span.Slice(4, 4);
		Span<byte> span = chunkData.Span;
		int length = span.Length;
		int num = length - 4;
		CRC32 = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(num, length - num));
	}

	public PngChunk(int contentLength, PngChunkType type)
	{
		ChunkLength = contentLength + 12;
		Type = type;
		ChunkData = new byte[ChunkLength];
		Memory<byte> chunkData = ChunkData;
		chunkData.Span.Slice(0, 4).WriteUInt32BigEndian((uint)contentLength);
		ReadOnlySpan<byte> readOnlySpan = Type.AsSpan();
		chunkData = ChunkData;
		readOnlySpan.CopyTo(chunkData.Span.Slice(4, 4));
		UpdateCrc32();
	}

	public PngChunk(PngChunkType type, ReadOnlySpan<byte> content)
	{
		int length = content.Length;
		ChunkLength = length + 12;
		Type = type;
		ChunkData = new byte[ChunkLength];
		Memory<byte> chunkData = ChunkData;
		chunkData.Span.Slice(0, 4).WriteUInt32BigEndian((uint)length);
		ReadOnlySpan<byte> readOnlySpan = Type.AsSpan();
		chunkData = ChunkData;
		readOnlySpan.CopyTo(chunkData.Span.Slice(4, 4));
		chunkData = ChunkData;
		Span<byte> span = chunkData.Span;
		content.CopyTo(span.Slice(8, span.Length - 4 - 8));
		UpdateCrc32();
	}

	private ref T ContentAsRef<T>() where T : struct
	{
		if (ContentLength < Unsafe.SizeOf<T>())
		{
			throw new InvalidOperationException("Content data is too short to be interpreted as " + typeof(T).Name + ".");
		}
		return ref MemoryMarshal.AsRef<T>(ContentData);
	}

	public ref PngcHRMChunk GetcHRMChunk()
	{
		if (Type != PngChunkType.cHRM)
		{
			throw new InvalidOperationException("Chunk is not a cHRM chunk.");
		}
		return ref ContentAsRef<PngcHRMChunk>();
	}

	public ref PnggAMAChunk GetgAMAChunk()
	{
		if (Type != PngChunkType.gAMA)
		{
			throw new InvalidOperationException("Chunk is not a gAMA chunk.");
		}
		return ref ContentAsRef<PnggAMAChunk>();
	}

	public ref PngsRGBChunk GetsRGBChunk()
	{
		if (Type != PngChunkType.sRGB)
		{
			throw new InvalidOperationException("Chunk is not a sRGB chunk.");
		}
		return ref ContentAsRef<PngsRGBChunk>();
	}

	public ref PngcICPChunk GetcICPChunk()
	{
		if (Type != PngChunkType.cICP)
		{
			throw new InvalidOperationException("Chunk is not a cICP chunk.");
		}
		return ref ContentAsRef<PngcICPChunk>();
	}

	public ref PngcLLIChunk GetcLLIChunk()
	{
		if (Type != PngChunkType.cLLI)
		{
			throw new InvalidOperationException("Chunk is not a cLLI chunk.");
		}
		return ref ContentAsRef<PngcLLIChunk>();
	}

	public byte[] GetiCCPChunk(out string profileName)
	{
		if (Type != PngChunkType.iCCP)
		{
			throw new InvalidOperationException("Chunk is not a iCCP chunk.");
		}
		Span<byte> contentData = ContentData;
		int num = ((ReadOnlySpan<byte>)contentData).IndexOf((byte)0);
		if (num + 7 > contentData.Length)
		{
			throw new IndexOutOfRangeException("iCCP chunk content is too short.");
		}
		profileName = Encoding.ASCII.GetString(contentData.Slice(0, num));
		int num2 = num + 2;
		using MemoryStream stream = new MemoryStream(contentData.Slice(num2, contentData.Length - num2).ToArray());
		using ZLibStream zLibStream = new ZLibStream(stream, CompressionMode.Decompress);
		using MemoryStream memoryStream = new MemoryStream();
		zLibStream.CopyTo(memoryStream);
		return memoryStream.ToArray();
	}

	public bool CheckCrc32()
	{
		Span<byte> span = ChunkData.Span;
		return (PngChunkHelper.Crc32(uint.MaxValue, span.Slice(4, span.Length - 4 - 4)) ^ 0xFFFFFFFFu) == CRC32;
	}

	public void UpdateCrc32()
	{
		uint num = uint.MaxValue;
		uint crc = num;
		Memory<byte> chunkData = ChunkData;
		Span<byte> span = chunkData.Span;
		num = PngChunkHelper.Crc32(crc, span.Slice(4, span.Length - 4 - 4));
		num ^= 0xFFFFFFFFu;
		CRC32 = num;
		chunkData = ChunkData;
		Span<byte> span2 = chunkData.Span;
		int length = span2.Length;
		int num2 = length - 4;
		BinaryPrimitives.WriteUInt32BigEndian(span2.Slice(num2, length - num2), CRC32);
	}
}
