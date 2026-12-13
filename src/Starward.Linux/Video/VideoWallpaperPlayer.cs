using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace Starward.Linux.Video;

/// <summary>
/// Decodes a video into CPU BGRA frames — used for **thumbnails only** since 2026-12-14.
/// </summary>
/// <remarks>
/// Responsible for: opening a local video file with libvlc, asking it to render into memory
/// (scaled down to <see cref="MaxFrameEdge"/>), and raising one <see cref="FrameReady"/> per decoded frame.
/// Not responsible for: the video wallpaper on screen (that runs through mpv and a GPU texture, see
/// <see cref="MpvVideoSurface"/>), downloading the video, audio, or XAML drawing.
/// Update when: another pixel layout is needed for thumbnails, or this is retired with the still-frame path.
/// </remarks>
public sealed class VideoWallpaperPlayer : IDisposable
{
    /// <summary>
    /// Frames are scaled down before they reach the caller: a video thumbnail is a small picture, so decoding
    /// 4K just to downscale it again would burn CPU for nothing.
    /// </summary>
    public const int MaxFrameEdge = 1280;

    private static readonly object InitLock = new();
    private static LibVLC? _libVlc;
    private static bool _initFailed;

    private readonly MediaPlayer _player;
    private readonly object _frameLock = new();

    private IntPtr _buffer;
    private byte[] _frame = [];
    private uint _width;
    private uint _height;
    private uint _pitch;
    private bool _disposed;

    /// <summary>Raised on a libvlc thread with a BGRA buffer that is valid only during the call.</summary>
    public event Action<byte[], int, int>? FrameReady;

    /// <summary>Raised when libvlc gives up on the file; the caller should fall back to a still image.</summary>
    public event Action<string>? Failed;

    private VideoWallpaperPlayer(LibVLC libVlc)
    {
        _player = new MediaPlayer(libVlc);
        _player.SetVideoFormatCallbacks(OnVideoFormat, OnVideoCleanup);
        _player.SetVideoCallbacks(OnLock, OnUnlock, OnDisplay);
        _player.EncounteredError += (_, _) => Failed?.Invoke("libvlc could not play the background video");
    }

    /// <summary>
    /// Creates a player, or returns null when libvlc cannot be loaded at all.
    /// </summary>
    public static VideoWallpaperPlayer? TryCreate()
    {
        LibVLC? libVlc = GetLibVlc();
        if (libVlc is null)
        {
            return null;
        }
        return new VideoWallpaperPlayer(libVlc);
    }

    private static LibVLC? GetLibVlc()
    {
        lock (InitLock)
        {
            if (_libVlc is not null || _initFailed)
            {
                return _libVlc;
            }
            try
            {
                LibVLCSharp.Shared.Core.Initialize();
                // 壁纸只要画面：关掉音频，避免和游戏/系统声音抢设备
                _libVlc = new LibVLC("--no-audio", "--quiet");
            }
            catch (Exception ex) when (ex is DllNotFoundException or VLCException or InvalidOperationException)
            {
                _initFailed = true;
                _libVlc = null;
            }
            return _libVlc;
        }
    }

    /// <summary>Starts looping <paramref name="file"/> from the beginning.</summary>
    public void Play(string file)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var media = new Media(_libVlc!, file, FromType.FromPath);
        media.AddOption(":input-repeat=65535");
        _player.Play(media);
    }

    public void Stop()
    {
        if (!_disposed)
        {
            _player.Stop();
        }
    }

    /// <summary>Pauses or resumes without losing the decoded position.</summary>
    public void SetPaused(bool paused)
    {
        if (!_disposed)
        {
            _player.SetPause(paused);
        }
    }

    private uint OnVideoFormat(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
    {
        // libvlc 会按我们写回的尺寸缩放画面，所以这里顺手把它压到 MaxFrameEdge 以内
        uint edge = Math.Max(width, height);
        if (edge > MaxFrameEdge)
        {
            double factor = (double)MaxFrameEdge / edge;
            width = Math.Max(2, (uint)(width * factor));
            height = Math.Max(2, (uint)(height * factor));
        }
        pitches = width * 4;
        lines = height;

        // "RV32" 在小端机器上就是 BGRA，和 SKColorType.Bgra8888 一致
        Span<byte> fourcc = stackalloc byte[4];
        "RV32"u8.CopyTo(fourcc);
        Marshal.Copy(fourcc.ToArray(), 0, chroma, 4);

        lock (_frameLock)
        {
            _width = width;
            _height = height;
            _pitch = pitches;
            int size = (int)(pitches * lines);
            if (_buffer == IntPtr.Zero || _frame.Length != size)
            {
                if (_buffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_buffer);
                }
                _buffer = Marshal.AllocHGlobal(size);
                _frame = new byte[size];
            }
        }
        return 1;
    }

    private IntPtr OnLock(IntPtr opaque, IntPtr planes)
    {
        Marshal.WriteIntPtr(planes, 0, _buffer);
        return _buffer;
    }

    private void OnUnlock(IntPtr opaque, IntPtr picture, IntPtr planes)
    {
    }

    private void OnDisplay(IntPtr opaque, IntPtr picture)
    {
        byte[] frame;
        int width;
        int height;
        uint pitch;
        lock (_frameLock)
        {
            if (_buffer == IntPtr.Zero || _width == 0 || _height == 0)
            {
                return;
            }
            width = (int)_width;
            height = (int)_height;
            pitch = _pitch;
            frame = _frame;
            Marshal.Copy(_buffer, frame, 0, frame.Length);
        }

        // 行间距可能大于 width*4，这里按 pitch 拷成紧凑的 BGRA 再交给调用方
        int rowBytes = width * 4;
        byte[] compact = frame;
        if (pitch != rowBytes)
        {
            compact = new byte[rowBytes * height];
            for (int y = 0; y < height; y++)
            {
                Buffer.BlockCopy(frame, (int)(y * pitch), compact, y * rowBytes, rowBytes);
            }
        }
        FrameReady?.Invoke(compact, width, height);
    }

    private void OnVideoCleanup(ref IntPtr opaque)
    {
        lock (_frameLock)
        {
            if (_buffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_buffer);
                _buffer = IntPtr.Zero;
            }
            _frame = [];
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        FrameReady = null;
        Failed = null;
        _player.Stop();
        _player.Dispose();
        lock (_frameLock)
        {
            if (_buffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_buffer);
                _buffer = IntPtr.Zero;
            }
            _frame = [];
        }
    }
}
