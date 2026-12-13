// MpvGlState.cs
//
// 负责：在把借来的 GL 上下文交给 libmpv 之前拍一份状态快照，渲染完原位还原。
// 不负责：上下文绑定（见 MpvVideoSurface.EnsureVerifiedContext）、mpv 的渲染目标（见 MpvRenderPlayer）。
// 何时更新：libmpv 的渲染路径或 Skia 对 GL 状态的假设变化时。

using System;

namespace Starward.Linux.Video;

/// <summary>
/// mpv 在自己的渲染过程中会改绑定、视口、混合与程序对象，而这些上下文是我们从宿主借来的、
/// 绘制还没结束就要还回去。状态脏着还回去的表现是整窗变黑（Skia 用旧状态画新帧）。
/// 这里只快照会被 mpv 动到的那些，还原成本可控。
/// </summary>
public readonly struct MpvGlState : IDisposable
{
    private const uint FramebufferBinding = 0x8CA6;
    private const uint CurrentProgram = 0x8B8D;
    private const uint VertexArrayBinding = 0x85B5;
    private const uint ActiveTexture = 0x84E0;
    private const uint TextureBinding2D = 0x8069;
    private const uint Viewport = 0x0BA2;
    private const uint ScissorBox = 0x0C10;
    private const uint ScissorTest = 0x0C11;
    private const uint Blend = 0x0BE2;
    private const uint DepthTest = 0x0B71;
    private const uint CullFace = 0x0B44;
    private const uint Texture0 = 0x84C0;

    private readonly int _framebuffer;
    private readonly int _program;
    private readonly int _vertexArray;
    private readonly int _activeTexture;
    private readonly int _texture;
    private readonly int[] _viewport;
    private readonly int[] _scissor;
    private readonly bool _scissorEnabled;
    private readonly bool _blendEnabled;
    private readonly bool _depthEnabled;
    private readonly bool _cullEnabled;

    private MpvGlState(int framebuffer, int program, int vertexArray, int activeTexture, int texture,
        int[] viewport, int[] scissor, bool scissorEnabled, bool blendEnabled, bool depthEnabled, bool cullEnabled)
    {
        _framebuffer = framebuffer;
        _program = program;
        _vertexArray = vertexArray;
        _activeTexture = activeTexture;
        _texture = texture;
        _viewport = viewport;
        _scissor = scissor;
        _scissorEnabled = scissorEnabled;
        _blendEnabled = blendEnabled;
        _depthEnabled = depthEnabled;
        _cullEnabled = cullEnabled;
    }

    /// <summary>拍快照；当前没有上下文时返回的结构不做事，Dispose 是空操作。</summary>
    public static MpvGlState Capture()
    {
        if (LibGl.glXGetCurrentContext() == IntPtr.Zero)
        {
            return default;
        }

        LibGl.glGetIntegerv(FramebufferBinding, out int framebuffer);
        LibGl.glGetIntegerv(CurrentProgram, out int program);
        LibGl.glGetIntegerv(VertexArrayBinding, out int vertexArray);
        LibGl.glGetIntegerv(ActiveTexture, out int activeTexture);
        LibGl.glGetIntegerv(TextureBinding2D, out int texture);
        int[] viewport = new int[4];
        int[] scissor = new int[4];
        LibGl.glGetIntegerv(Viewport, viewport);
        LibGl.glGetIntegerv(ScissorBox, scissor);
        return new MpvGlState(framebuffer, program, vertexArray, activeTexture, texture, viewport, scissor,
            LibGl.glIsEnabled(ScissorTest) != 0, LibGl.glIsEnabled(Blend) != 0, LibGl.glIsEnabled(DepthTest) != 0, LibGl.glIsEnabled(CullFace) != 0);
    }

    public void Dispose()
    {
        if (_viewport is null || LibGl.glXGetCurrentContext() == IntPtr.Zero)
        {
            return;
        }

        LibGl.glUseProgram((uint)_program);
        LibGl.glBindVertexArray((uint)_vertexArray);
        LibGl.glActiveTexture((uint)_activeTexture);
        LibGl.glBindTexture(TextureBinding2D, (uint)_texture);
        LibGl.glViewport(_viewport[0], _viewport[1], _viewport[2], _viewport[3]);
        LibGl.glScissor(_scissor[0], _scissor[1], _scissor[2], _scissor[3]);
        Toggle(ScissorTest, _scissorEnabled);
        Toggle(Blend, _blendEnabled);
        Toggle(DepthTest, _depthEnabled);
        Toggle(CullFace, _cullEnabled);
        LibGl.glBindFramebuffer(FramebufferBinding, _framebuffer);
        LibGl.glActiveTexture(Texture0);
    }

    private static void Toggle(uint capability, bool enabled)
    {
        if (enabled)
        {
            LibGl.glEnable(capability);
        }
        else
        {
            LibGl.glDisable(capability);
        }
    }

}
