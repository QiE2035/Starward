// mpv OpenGL render API 对调用方上下文的 GL 状态约定：每次 mpv_render_* 调用时，除少量例外外都要求
// 上下文处于 OpenGL 标准默认值（见 /usr/include/mpv/render_gl.h 的 "OpenGL state" 一节）。
//
// 负责什么：在调用 mpv 之前，把 Uno/Skia 在同一 GL 上下文上留下的非默认状态重置回默认值。
// 不负责什么：mpv 渲染流程与纹理/FBO 生命周期（MpvRenderPlayer）；Skia 的状态缓存由 Uno 每次 present 的
//            ResetContext 兜底。
// 何时更新：mpv 升级改变状态约定，或发现新的 GL 状态泄漏来源时。

using System;
using System.Runtime.InteropServices;

namespace Starward.Linux.Video;

internal static class MpvGlState
{
    private const string Library = "libGL.so.1";

    // 开关类能力（默认关闭）。
    private const uint Blend = 0x0BE2;
    private const uint DepthTest = 0x0B71;
    private const uint StencilTest = 0x0B90;
    private const uint ScissorTest = 0x0C11;
    private const uint CullFace = 0x0B44;
    private const uint PolygonOffsetFill = 0x8037;
    private const uint SampleAlphaToCoverage = 0x809E;
    private const uint SampleCoverage = 0x80A0;
    private const uint ColorLogicOp = 0x0BF2;
    private const uint FramebufferSrgb = 0x8DB9;
    private const uint RasterizerDiscard = 0x8C89;

    private const uint Texture2D = 0x0DE1;
    private const uint ArrayBuffer = 0x8892;
    private const uint ElementArrayBuffer = 0x8893;
    private const uint PixelPackBuffer = 0x88EB;
    private const uint PixelUnpackBuffer = 0x88EC;
    private const uint UniformBuffer = 0x8A11;

    private const uint PackAlignment = 0x0D05;
    private const uint UnpackAlignment = 0x0CF5;
    private const uint PackRowLength = 0x0D02;
    private const uint PackSkipPixels = 0x0D04;
    private const uint PackSkipRows = 0x0D03;
    private const uint UnpackRowLength = 0x0CF2;
    private const uint UnpackSkipPixels = 0x0CF4;
    private const uint UnpackSkipRows = 0x0CF3;
    private const uint UnpackSkipImages = 0x806D;
    private const uint UnpackImageHeight = 0x806E;
    private const uint PackSwapBytes = 0x0D00;
    private const uint PackLsbFirst = 0x0D01;
    private const uint UnpackSwapBytes = 0x0CF0;
    private const uint UnpackLsbFirst = 0x0CF1;

    private const uint Less = 0x0201;
    private const uint One = 1;
    private const uint Zero = 0;
    private const uint FuncAdd = 0x8006;
    private const uint FrontAndBack = 0x0408;
    private const uint Fill = 0x1B02;
    private const uint Ccw = 0x0901;
    private const uint Back = 0x0405;
    private const uint Texture0 = 0x84C0;

    /// <summary>把当前上下文里可能影响 mpv 的 GL 状态恢复为默认值。调用时上下文必须为当前。</summary>
    public static void ResetToDefaults()
    {
        try
        {
            // 固定功能开关：默认全部关闭。
            glDisable(Blend);
            glDisable(DepthTest);
            glDisable(StencilTest);
            glDisable(ScissorTest);
            glDisable(CullFace);
            glDisable(PolygonOffsetFill);
            glDisable(SampleAlphaToCoverage);
            glDisable(SampleCoverage);
            glDisable(ColorLogicOp);
            glDisable(FramebufferSrgb);
            glDisable(RasterizerDiscard);

            glColorMask(1, 1, 1, 1);
            glDepthMask(1);
            glDepthFunc(Less);
            glBlendEquation(FuncAdd);
            glBlendFuncSeparate(One, Zero, One, Zero);
            glPolygonMode(FrontAndBack, Fill);
            glFrontFace(Ccw);
            glCullFace(Back);

            // 对象绑定清零；mpv 会自己绑定需要的程序/缓冲/纹理。
            glUseProgram(0);
            glBindVertexArray(0);
            glBindBuffer(ArrayBuffer, 0);
            glBindBuffer(ElementArrayBuffer, 0);
            glBindBuffer(PixelPackBuffer, 0);
            glBindBuffer(PixelUnpackBuffer, 0);
            glBindBuffer(UniformBuffer, 0);

            // 所有纹理单元都回到单元 0 + 无绑定 + 无 sampler 对象。
            for (uint unit = 0; unit < 16; unit++)
            {
                glActiveTexture(Texture0 + unit);
                glBindTexture(Texture2D, 0);
                glBindSampler(unit, 0);
            }

            glActiveTexture(Texture0);
            glBindTexture(Texture2D, 0);
            glBindFramebuffer(0x8D40 /* GL_FRAMEBUFFER */, 0);

            // 像素搬运参数：Skia 可能留下行长度/skip/swap 设置，mpv 上传纹理时会被它们影响。
            glPixelStorei(PackAlignment, 4);
            glPixelStorei(UnpackAlignment, 4);
            glPixelStorei(PackRowLength, 0);
            glPixelStorei(PackSkipPixels, 0);
            glPixelStorei(PackSkipRows, 0);
            glPixelStorei(UnpackRowLength, 0);
            glPixelStorei(UnpackSkipPixels, 0);
            glPixelStorei(UnpackSkipRows, 0);
            glPixelStorei(UnpackSkipImages, 0);
            glPixelStorei(UnpackImageHeight, 0);
            glPixelStorei(PackSwapBytes, 0);
            glPixelStorei(PackLsbFirst, 0);
            glPixelStorei(UnpackSwapBytes, 0);
            glPixelStorei(UnpackLsbFirst, 0);
        }
        catch (Exception e)
        {
            Logger.Warn($"video: resetting GL state for mpv failed: {e.Message}");
        }
    }

    [DllImport(Library, EntryPoint = "glDisable")]
    private static extern void glDisable(uint cap);

    [DllImport(Library, EntryPoint = "glColorMask")]
    private static extern void glColorMask(byte red, byte green, byte blue, byte alpha);

    [DllImport(Library, EntryPoint = "glDepthMask")]
    private static extern void glDepthMask(byte flag);

    [DllImport(Library, EntryPoint = "glDepthFunc")]
    private static extern void glDepthFunc(uint func);

    [DllImport(Library, EntryPoint = "glBlendEquation")]
    private static extern void glBlendEquation(uint mode);

    [DllImport(Library, EntryPoint = "glBlendFuncSeparate")]
    private static extern void glBlendFuncSeparate(uint srcRgb, uint dstRgb, uint srcAlpha, uint dstAlpha);

    [DllImport(Library, EntryPoint = "glPolygonMode")]
    private static extern void glPolygonMode(uint face, uint mode);

    [DllImport(Library, EntryPoint = "glFrontFace")]
    private static extern void glFrontFace(uint mode);

    [DllImport(Library, EntryPoint = "glCullFace")]
    private static extern void glCullFace(uint mode);

    [DllImport(Library, EntryPoint = "glUseProgram")]
    private static extern void glUseProgram(uint program);

    [DllImport(Library, EntryPoint = "glBindVertexArray")]
    private static extern void glBindVertexArray(uint array);

    [DllImport(Library, EntryPoint = "glBindBuffer")]
    private static extern void glBindBuffer(uint target, uint buffer);

    [DllImport(Library, EntryPoint = "glActiveTexture")]
    private static extern void glActiveTexture(uint texture);

    [DllImport(Library, EntryPoint = "glBindTexture")]
    private static extern void glBindTexture(uint target, uint texture);

    [DllImport(Library, EntryPoint = "glBindSampler")]
    private static extern void glBindSampler(uint unit, uint sampler);

    [DllImport(Library, EntryPoint = "glBindFramebuffer")]
    private static extern void glBindFramebuffer(uint target, int framebuffer);

    [DllImport(Library, EntryPoint = "glPixelStorei")]
    private static extern void glPixelStorei(uint pname, int param);
}
