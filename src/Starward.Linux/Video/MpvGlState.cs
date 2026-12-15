// mpv OpenGL render API 对调用方上下文的 GL 状态约定：每次 mpv_render_* 调用时，除少量例外外都要求
// 上下文处于 OpenGL 标准默认值（见 /usr/include/mpv/render_gl.h 的 "OpenGL state" 一节）。
//
// 负责什么：在调用 mpv 之前把 Uno/Skia 在同一 GL 上下文上留下的非默认状态重置回默认值；调用结束后把
//            进入前的 GL 状态原样还回去，让 Skia 的 GL 状态缓存继续成立（否则 mpv 留下的默认状态会让
//            Skia 误以为自己的 program/纹理/FBO/混合仍绑着，后续绘制打到错误目标，表现为整窗透明闪烁）。
// 不负责什么：mpv 渲染流程与纹理/FBO 生命周期（MpvRenderPlayer）。
// 何时更新：mpv 升级改变状态约定，或发现新的 GL 状态泄漏来源时。

using System;
using System.Runtime.InteropServices;

namespace Starward.Linux.Video;

/// <summary>进入 mpv 之前的 GL 状态快照，只覆盖本文件会改动（或 mpv 约定可能改动）的那些状态。</summary>
internal unsafe struct GlStateSnapshot
{
    public const int CapCount = 12;
    public const int TextureUnitCount = 16;
    public const int PixelStoreCount = 15;

    public fixed byte Caps[CapCount];
    public fixed byte ColorMask[4];
    public byte DepthMask;
    public int DepthFunc;
    public int BlendSrcRgb;
    public int BlendDstRgb;
    public int BlendSrcAlpha;
    public int BlendDstAlpha;
    public int BlendEquationRgb;
    public int BlendEquationAlpha;
    public fixed int PolygonMode[2];
    public int FrontFace;
    public int CullFaceMode;
    public int Program;
    public int VertexArray;
    public int ArrayBuffer;
    public int ElementArrayBuffer;
    public int PixelPackBuffer;
    public int PixelUnpackBuffer;
    public int UniformBuffer;
    public int ActiveTexture;
    public fixed int TextureBindings[TextureUnitCount];
    public fixed int SamplerBindings[TextureUnitCount];
    public int DrawFramebuffer;
    public fixed int PackStore[PixelStoreCount];
    public fixed int Viewport[4];
    public fixed int ScissorBox[4];
    public fixed float ClearColor[4];
}

internal static unsafe class MpvGlState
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
    private const uint Dither = 0x0BD0;

    private static readonly uint[] Caps =
    [
        Blend, DepthTest, StencilTest, ScissorTest, CullFace, PolygonOffsetFill,
        SampleAlphaToCoverage, SampleCoverage, ColorLogicOp, FramebufferSrgb,
        RasterizerDiscard, Dither,
    ];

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
    private const uint PackCompressedBlockWidth = 0x0D0C; // GL_PACK_COMPRESSED_BLOCK_WIDTH, not reset by us

    private static readonly uint[] PixelStorePnames =
    [
        PackAlignment, UnpackAlignment, PackRowLength, PackSkipPixels, PackSkipRows,
        UnpackRowLength, UnpackSkipPixels, UnpackSkipRows, UnpackSkipImages, UnpackImageHeight,
        PackSwapBytes, PackLsbFirst, UnpackSwapBytes, UnpackLsbFirst, PackCompressedBlockWidth,
    ];

    private const uint CurrentProgram = 0x8B8D;
    private const uint VertexArrayBinding = 0x85B5;
    private const uint ArrayBufferBinding = 0x8894;
    private const uint ElementArrayBufferBinding = 0x8895;
    private const uint PixelPackBufferBinding = 0x88ED;
    private const uint PixelUnpackBufferBinding = 0x88EF;
    private const uint UniformBufferBinding = 0x8A28;
    private const uint ActiveTexturePname = 0x84E0;
    private const uint TextureBinding2D = 0x8069;
    private const uint SamplerBinding = 0x8919;
    private const uint FramebufferBindingPname = 0x8CA6;
    private const uint ColorWritemask = 0x0C23;
    private const uint DepthWritemask = 0x0B72;
    private const uint DepthFuncPname = 0x0B74;
    private const uint BlendSrcRgbPname = 0x80C9;
    private const uint BlendDstRgbPname = 0x80C8;
    private const uint BlendSrcAlphaPname = 0x80CB;
    private const uint BlendDstAlphaPname = 0x80CA;
    private const uint BlendEquationRgbPname = 0x8009;
    private const uint BlendEquationAlphaPname = 0x883D;
    private const uint PolygonModePname = 0x0B40;
    private const uint FrontFacePname = 0x0B46;
    private const uint CullFaceModePname = 0x0B45;
    private const uint ViewportPname = 0x0BA2;
    private const uint ScissorBoxPname = 0x0C10;
    private const uint ColorClearValuePname = 0x0C22;

    private const uint Front = 0x0404;
    private const uint Back = 0x0405;
    private const uint Less = 0x0201;
    private const uint One = 1;
    private const uint Zero = 0;
    private const uint FuncAdd = 0x8006;
    private const uint Fill = 0x1B02;
    private const uint Ccw = 0x0901;
    private const uint FrontAndBack = 0x0408;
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

    /// <summary>
    /// 记录进入 mpv 之前的 GL 状态。返回 false 表示查询失败（调用方不应再做 Restore，以免用零值覆盖）。
    /// </summary>
    public static bool TryCapture(out GlStateSnapshot state)
    {
        GlStateSnapshot s = default;
        try
        {
            // capabilities
            for (int i = 0; i < GlStateSnapshot.CapCount; i++)
            {
                s.Caps[i] = glIsEnabled(Caps[i]);
            }

            byte* colorMask = s.ColorMask;
            glGetBooleanv(ColorWritemask, colorMask);

            byte depthMask = 0;
            glGetBooleanv(DepthWritemask, &depthMask);
            s.DepthMask = depthMask;

            s.DepthFunc = GetInt(DepthFuncPname);
            s.BlendSrcRgb = GetInt(BlendSrcRgbPname);
            s.BlendDstRgb = GetInt(BlendDstRgbPname);
            s.BlendSrcAlpha = GetInt(BlendSrcAlphaPname);
            s.BlendDstAlpha = GetInt(BlendDstAlphaPname);
            s.BlendEquationRgb = GetInt(BlendEquationRgbPname);
            s.BlendEquationAlpha = GetInt(BlendEquationAlphaPname);

            int* polygonMode = s.PolygonMode;
            glGetIntegerv(PolygonModePname, polygonMode);

            s.FrontFace = GetInt(FrontFacePname);
            s.CullFaceMode = GetInt(CullFaceModePname);
            s.Program = GetInt(CurrentProgram);
            s.VertexArray = GetInt(VertexArrayBinding);
            s.ArrayBuffer = GetInt(ArrayBufferBinding);
            s.ElementArrayBuffer = GetInt(ElementArrayBufferBinding);
            s.PixelPackBuffer = GetInt(PixelPackBufferBinding);
            s.PixelUnpackBuffer = GetInt(PixelUnpackBufferBinding);
            s.UniformBuffer = GetInt(UniformBufferBinding);
            s.DrawFramebuffer = GetInt(FramebufferBindingPname);
            s.ActiveTexture = GetInt(ActiveTexturePname);

            for (uint unit = 0; unit < GlStateSnapshot.TextureUnitCount; unit++)
            {
                glActiveTexture(Texture0 + unit);
                s.TextureBindings[unit] = GetInt(TextureBinding2D);
                int sampler = 0;
                glGetIntegeri_v(SamplerBinding, unit, &sampler);
                s.SamplerBindings[unit] = sampler;
            }

            // 恢复查询前的活动纹理单元，避免「只是查询」也改变上下文状态。
            glActiveTexture((uint)s.ActiveTexture);

            for (int i = 0; i < GlStateSnapshot.PixelStoreCount; i++)
            {
                s.PackStore[i] = GetInt(PixelStorePnames[i]);
            }

            int* viewport = s.Viewport;
            glGetIntegerv(ViewportPname, viewport);
            int* scissorBox = s.ScissorBox;
            glGetIntegerv(ScissorBoxPname, scissorBox);
            float* clearColor = s.ClearColor;
            glGetFloatv(ColorClearValuePname, clearColor);
            state = s;
            return true;
        }
        catch (Exception e)
        {
            Logger.Warn($"video: capturing GL state before mpv failed: {e.Message}");
            state = default;
            return false;
        }
    }

    /// <summary>
    /// 把 <see cref="TryCapture"/> 记下的状态原样还回 GL 上下文，使 Skia 之前建立的 GL 状态缓存重新与
    /// 上下文一致。调用时上下文必须为当前，且状态之后没被别的代码改过。
    /// </summary>
    public static void Restore(in GlStateSnapshot state)
    {
        try
        {
            GlStateSnapshot s = state;
            for (int i = 0; i < GlStateSnapshot.CapCount; i++)
            {
                if (s.Caps[i] != 0)
                {
                    glEnable(Caps[i]);
                }
                else
                {
                    glDisable(Caps[i]);
                }
            }

            glColorMask(s.ColorMask[0], s.ColorMask[1], s.ColorMask[2], s.ColorMask[3]);
            glDepthMask(s.DepthMask);
            glDepthFunc((uint)s.DepthFunc);
            glBlendEquationSeparate((uint)s.BlendEquationRgb, (uint)s.BlendEquationAlpha);
            glBlendFuncSeparate(
                (uint)s.BlendSrcRgb,
                (uint)s.BlendDstRgb,
                (uint)s.BlendSrcAlpha,
                (uint)s.BlendDstAlpha);
            glPolygonMode(Front, (uint)s.PolygonMode[0]);
            glPolygonMode(Back, (uint)s.PolygonMode[1]);
            glFrontFace((uint)s.FrontFace);
            glCullFace((uint)s.CullFaceMode);

            glUseProgram((uint)s.Program);
            glBindVertexArray((uint)s.VertexArray);
            glBindBuffer(ArrayBuffer, (uint)s.ArrayBuffer);
            glBindBuffer(ElementArrayBuffer, (uint)s.ElementArrayBuffer);
            glBindBuffer(PixelPackBuffer, (uint)s.PixelPackBuffer);
            glBindBuffer(PixelUnpackBuffer, (uint)s.PixelUnpackBuffer);
            glBindBuffer(UniformBuffer, (uint)s.UniformBuffer);
            glBindFramebuffer(0x8D40 /* GL_FRAMEBUFFER */, s.DrawFramebuffer);

            for (uint unit = 0; unit < GlStateSnapshot.TextureUnitCount; unit++)
            {
                glActiveTexture(Texture0 + unit);
                glBindTexture(Texture2D, (uint)s.TextureBindings[unit]);
                glBindSampler(unit, (uint)s.SamplerBindings[unit]);
            }

            glActiveTexture((uint)s.ActiveTexture);

            for (int i = 0; i < GlStateSnapshot.PixelStoreCount; i++)
            {
                glPixelStorei(PixelStorePnames[i], s.PackStore[i]);
            }

            glViewport(s.Viewport[0], s.Viewport[1], s.Viewport[2], s.Viewport[3]);
            glScissor(s.ScissorBox[0], s.ScissorBox[1], s.ScissorBox[2], s.ScissorBox[3]);
            glClearColor(s.ClearColor[0], s.ClearColor[1], s.ClearColor[2], s.ClearColor[3]);
        }
        catch (Exception e)
        {
            Logger.Warn($"video: restoring GL state after mpv failed: {e.Message}");
        }
    }

    private static int GetInt(uint pname)
    {
        int value = 0;
        glGetIntegerv(pname, &value);
        return value;
    }

    [DllImport(Library, EntryPoint = "glEnable")]
    private static extern void glEnable(uint cap);

    [DllImport(Library, EntryPoint = "glDisable")]
    private static extern void glDisable(uint cap);

    [DllImport(Library, EntryPoint = "glIsEnabled")]
    private static extern byte glIsEnabled(uint cap);

    [DllImport(Library, EntryPoint = "glGetIntegerv")]
    private static extern void glGetIntegerv(uint pname, int* data);

    [DllImport(Library, EntryPoint = "glGetBooleanv")]
    private static extern void glGetBooleanv(uint pname, byte* data);

    [DllImport(Library, EntryPoint = "glGetFloatv")]
    private static extern void glGetFloatv(uint pname, float* data);

    [DllImport(Library, EntryPoint = "glGetIntegeri_v")]
    private static extern void glGetIntegeri_v(uint target, uint index, int* data);

    [DllImport(Library, EntryPoint = "glColorMask")]
    private static extern void glColorMask(byte red, byte green, byte blue, byte alpha);

    [DllImport(Library, EntryPoint = "glDepthMask")]
    private static extern void glDepthMask(byte flag);

    [DllImport(Library, EntryPoint = "glDepthFunc")]
    private static extern void glDepthFunc(uint func);

    [DllImport(Library, EntryPoint = "glBlendEquation")]
    private static extern void glBlendEquation(uint mode);

    [DllImport(Library, EntryPoint = "glBlendEquationSeparate")]
    private static extern void glBlendEquationSeparate(uint modeRgb, uint modeAlpha);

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

    [DllImport(Library, EntryPoint = "glViewport")]
    private static extern void glViewport(int x, int y, int width, int height);

    [DllImport(Library, EntryPoint = "glScissor")]
    private static extern void glScissor(int x, int y, int width, int height);

    [DllImport(Library, EntryPoint = "glClearColor")]
    private static extern void glClearColor(float red, float green, float blue, float alpha);
}
