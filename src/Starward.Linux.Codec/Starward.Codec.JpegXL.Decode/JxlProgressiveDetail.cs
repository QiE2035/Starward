namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// <para>
/// Types of progressive detail.
/// Setting a progressive detail with value N implies all progressive details
/// with smaller or equal value. Currently only the following level of
/// progressive detail is implemented:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kDC" /> (which implies <see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kFrames" />)</description></item>
/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kLastPasses" /> (which implies <see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kDC" /> and <see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kFrames" />)</description></item>
/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kPasses" /> (which implies <see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kLastPasses" />, <see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kDC" /> and <see cref="F:Starward.Codec.JpegXL.Decode.JxlProgressiveDetail.kFrames" />)</description></item>
/// </list>
/// </summary>
public enum JxlProgressiveDetail
{
	/// <summary>
	/// after completed kRegularFrames
	/// </summary>
	kFrames,
	/// <summary>
	/// after completed DC (1:8)
	/// </summary>
	kDC,
	/// <summary>
	/// after completed AC passes that are the last pass for their resolution target.
	/// </summary>
	kLastPasses,
	/// <summary>
	/// after completed AC passes that are not the last pass for their resolution target.
	/// </summary>
	kPasses,
	/// <summary>
	/// during DC frame when lower resolution are completed (1:32, 1:16)
	/// </summary>
	kDCProgressive,
	/// <summary>
	/// after completed groups
	/// </summary>
	kDCGroups,
	/// <summary>
	/// after completed groups
	/// </summary>
	kGroups
}
