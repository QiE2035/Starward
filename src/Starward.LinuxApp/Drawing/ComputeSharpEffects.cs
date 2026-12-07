// ComputeSharpEffects: the ComputeSharp WinUI effect surface, provided here because the package only
// ships a Windows target.
//
// Responsible for: CanvasEffect (build/configure graph split), CanvasEffectGraph and
//                  PixelShaderEffect<T> with sources, constant buffer and precision hint — the API
//                  upstream's HDR and sRGB colour code is written against.
// Not responsible for: ColorMatrixEffect — its property type (Matrix5x4) collides with Uno's internal
//                      copy of the same name, see docs/linux-port/porting-ledger.md §2.4.
//                      Also not responsible for: running HLSL. ComputeSharp compiles shaders to HLSL for Direct2D; the five
//                      shader bodies upstream uses are mirrored as C# pixel maths in ShaderKernels.
// Update when: upstream uses an effect member that is not mirrored here.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using SkiaSharp;
using Windows.Foundation;
using Windows.Graphics.Effects;

namespace Microsoft.Graphics.Canvas.Effects;


/// <summary>Base for effects: builds a node graph, then renders the registered output node.</summary>
public abstract class SkiaEffect : ICanvasImage, IGraphicsEffectSource, IDisposable
{
    internal abstract void BuildGraph(SkiaEffectGraph effectGraph);

    

    /// <summary>
    /// Renders this effect: builds the graph, then flattens its output node. Leaf effects that
    /// register themselves as the output render their own pixels instead of recursing.
    /// </summary>
    internal virtual SKImage RenderNode()
    {
        var graph = new SkiaEffectGraph();
        BuildGraph(graph);
        var output = graph.Output
            ?? throw new InvalidOperationException($"{GetType().Name} registered no output node.");
        return ReferenceEquals(output, this)
            ? RenderPixels()
            : EffectRender.Render(output);
    }

    /// <summary>Pixel production for effects that are their own output node.</summary>
    protected virtual SKImage RenderPixels() =>
        throw new NotSupportedException($"{GetType().Name} registers itself as the output but draws nothing.");

    public SKImage ToSkImage() => RenderNode();

    /// <summary>Win2D effects are disposable; the Skia graph holds no unmanaged handle we must free eagerly.</summary>
    public void Dispose() { }

    public BitmapSize SizeInPixels
    {
        get
        {
            using var image = RenderNode();
            return new BitmapSize(image.Width, image.Height);
        }
    }

    public Size Size => new(SizeInPixels.Width, SizeInPixels.Height);

    public Rect Bounds => new(0, 0, SizeInPixels.Width, SizeInPixels.Height);
}

/// <summary>Collects the nodes of one effect pass and records which one is the output.</summary>
public sealed class SkiaEffectGraph
{
    internal IGraphicsEffectSource? Output { get; private set; }

    public void RegisterOutputNode(IGraphicsEffectSource node) => Output = node;
}

/// <summary>A pixel shader pass; the shader body is mirrored in <see cref="ShaderKernels"/>.</summary>
public abstract class SkiaPixelShaderEffect<T> : SkiaEffect where T : unmanaged
{
    private readonly List<IGraphicsEffectSource?> _sources = new();

    protected SkiaPixelShaderEffect()
    {
        for (int i = 0; i < ShaderKernels.InputCount(typeof(T)); i++)
        {
            _sources.Add(null);
        }
    }

    public IList<IGraphicsEffectSource?> Sources => _sources;

    public T ConstantBuffer { get; set; }

    public CanvasBufferPrecision? BufferPrecision { get; set; }

    internal override void BuildGraph(SkiaEffectGraph effectGraph) => effectGraph.RegisterOutputNode(this);

    protected override SKImage RenderPixels() => ShaderKernels.Render(typeof(T).Name, _sources, ConstantFloats());

    /// <summary>Reads the constant buffer the same way Direct2D hands it to HLSL: a float array.</summary>
    private float[] ConstantFloats()
    {
        T value = ConstantBuffer;
        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref value, 1));
        var floats = new float[bytes.Length / 4];
        for (int i = 0; i < floats.Length; i++)
        {
            floats[i] = BitConverter.ToSingle(bytes.Slice(i * 4, 4));
        }
        return floats;
    }
}
