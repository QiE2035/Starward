using System;

namespace Starward.Codec.AVIF;

public class avifException : Exception
{
	public avifResult avifResult { get; private set; }

	public avifException(string message)
		: base(message)
	{
	}

	public avifException(avifResult result, string message)
		: base(message)
	{
		avifResult = result;
	}

	public static void ThrowIfFailed(avifResult result, string? message = null)
	{
		if (result != avifResult.OK)
		{
			string text = avifNativeMethod.avifResultToString(result).ToString();
			if (!string.IsNullOrWhiteSpace(message))
			{
				text = message + " " + text;
			}
			throw new avifException(result, text);
		}
	}
}
