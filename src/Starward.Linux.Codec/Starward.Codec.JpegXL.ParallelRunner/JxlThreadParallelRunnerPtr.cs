namespace Starward.Codec.JpegXL.ParallelRunner;

/// <summary>
/// Opaque structure that holds the JxlThreadParallelRunner.
/// </summary>
public struct JxlThreadParallelRunnerPtr
{
	private nint _ptr;

	/// <summary>
	/// Implicit conversion to <see cref="T:System.IntPtr" />.
	/// </summary>
	/// <param name="ptr"></param>
	public static implicit operator nint(JxlThreadParallelRunnerPtr ptr)
	{
		return ptr._ptr;
	}

	/// <summary>
	/// Implicit conversion from <see cref="T:System.IntPtr" />.
	/// </summary>
	/// <param name="ptr"></param>
	public static implicit operator JxlThreadParallelRunnerPtr(nint ptr)
	{
		return new JxlThreadParallelRunnerPtr
		{
			_ptr = ptr
		};
	}

	/// <summary>
	/// Gets the default thread parallel runner.
	/// </summary>
	/// <returns></returns>
	public static JxlThreadParallelRunnerPtr GetDefault()
	{
		return JxlParallelRunnerNativeMethod.JxlThreadParallelRunnerCreate(0, JxlParallelRunnerNativeMethod.JxlThreadParallelRunnerDefaultNumWorkerThreads());
	}
}
