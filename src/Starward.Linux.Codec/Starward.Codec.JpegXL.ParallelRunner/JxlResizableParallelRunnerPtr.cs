namespace Starward.Codec.JpegXL.ParallelRunner;

/// <summary>
/// Opaque structure that holds the JxlResizableParallelRunner.
/// </summary>
public struct JxlResizableParallelRunnerPtr
{
	private nint _ptr;

	/// <summary>
	/// Implicit conversion to <see cref="T:System.IntPtr" />.
	/// </summary>
	/// <param name="ptr"></param>
	public static implicit operator nint(JxlResizableParallelRunnerPtr ptr)
	{
		return ptr._ptr;
	}

	/// <summary>
	/// Implicit conversion from <see cref="T:System.IntPtr" />.
	/// </summary>
	/// <param name="ptr"></param>
	public static implicit operator JxlResizableParallelRunnerPtr(nint ptr)
	{
		return new JxlResizableParallelRunnerPtr
		{
			_ptr = ptr
		};
	}

	/// <summary>
	/// Gets the default resizable parallel runner.
	/// </summary>
	/// <returns></returns>
	public static JxlResizableParallelRunnerPtr GetDefault()
	{
		return JxlParallelRunnerNativeMethod.JxlResizableParallelRunnerCreate(0);
	}
}
