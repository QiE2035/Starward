using System;
using System.Buffers.Binary;
using System.IO;

namespace Starward.Codec.PNG;

public class PngReader : IDisposable
{
	private Memory<byte>? data;

	private int position;

	private Stream? stream;

	public static readonly byte[] PngSignature = new byte[8] { 137, 80, 78, 71, 13, 10, 26, 10 };

	public static readonly byte[] IENDSignature = new byte[12]
	{
		0, 0, 0, 0, 73, 69, 78, 68, 174, 66,
		96, 130
	};

	public PngReader(byte[] data)
	{
		this.data = data;
		CheckPngSignature(data);
		position = 8;
	}

	public PngReader(Stream stream)
	{
		this.stream = stream;
		CheckPngSignature(stream);
	}

	private static void CheckPngSignature(ReadOnlySpan<byte> data)
	{
		if (data.Length < 8)
		{
			throw new InvalidDataException("Data is too short to be a valid PNG file.");
		}
		if (!data.Slice(0, 8).SequenceEqual(PngSignature))
		{
			throw new InvalidDataException("Data is not a valid PNG file.");
		}
	}

	private static void CheckPngSignature(Stream stream)
	{
		if (stream.Length < 8)
		{
			throw new InvalidDataException("Data is too short to be a valid PNG file.");
		}
		Span<byte> span = stackalloc byte[8];
		stream.ReadExactly(span);
		if (!((ReadOnlySpan<byte>)span).SequenceEqual((ReadOnlySpan<byte>)PngSignature))
		{
			throw new InvalidDataException("Data is not a valid PNG file.");
		}
	}

	public PngChunk GetNextChunk()
	{
		if (data.HasValue)
		{
			int num = position + 12;
			Memory<byte> value = data.Value;
			if (num > value.Length)
			{
				throw new IndexOutOfRangeException("No more chunks available.");
			}
			value = data.Value;
			uint num2 = BinaryPrimitives.ReadUInt32BigEndian(value.Span.Slice(position, 4)) + 12;
			long num3 = position + num2;
			value = data.Value;
			if (num3 > value.Length)
			{
				throw new IndexOutOfRangeException("No more chunks available.");
			}
			value = data.Value;
			Memory<byte> chunkData = value.Slice(position, (int)num2);
			position += (int)num2;
			return new PngChunk(chunkData);
		}
		if (stream != null)
		{
			if (stream.Position + 12 > stream.Length)
			{
				throw new EndOfStreamException("No more chunks available.");
			}
			Span<byte> buffer = stackalloc byte[8];
			stream.ReadExactly(buffer);
			uint num4 = BinaryPrimitives.ReadUInt32BigEndian(buffer.Slice(0, 4));
			if (stream.Position + num4 + 4 > stream.Length)
			{
				throw new EndOfStreamException("No more chunks available.");
			}
			Memory<byte> chunkData2 = new byte[num4 + 12];
			buffer.CopyTo(chunkData2.Span.Slice(0, 8));
			stream.ReadExactly(chunkData2.Span.Slice(8, (int)(num4 + 4)));
			return new PngChunk(chunkData2);
		}
		throw new InvalidOperationException("No data source available.");
	}

	public void Dispose()
	{
		stream?.Dispose();
	}
}
