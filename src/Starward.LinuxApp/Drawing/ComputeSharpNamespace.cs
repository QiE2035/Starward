// ComputeSharpNamespace: the effect types upstream imports from ComputeSharp.D2D1.WinUI.
//
// Responsible for: satisfying `using ComputeSharp.D2D1.WinUI;` in upstream's colour code. The
//                  package only ships a Windows target, so CanvasEffect, CanvasEffectGraph and
//                  PixelShaderEffect<T> are re-declared here on top of the Skia-backed
//                  implementations in Microsoft.Graphics.Canvas.Effects.
// Not responsible for: behaviour; the graph is bridged straight through.
// Update when: the package gains a portable target, or upstream imports more of its names.

using Microsoft.Graphics.Canvas.Effects;
using Windows.Graphics.Effects;

namespace ComputeSharp.D2D1.WinUI;

/// <summary>The graph handed to <see cref="CanvasEffect.BuildEffectGraph"/>.</summary>
public interface CanvasEffectGraph
{
    void RegisterOutputNode(object node);
}

/// <summary>Base class upstream's effects derive from.</summary>
public abstract class CanvasEffect : SkiaEffect
{
    protected abstract void BuildEffectGraph(CanvasEffectGraph effectGraph);

    protected abstract void ConfigureEffectGraph(CanvasEffectGraph effectGraph);

    internal sealed override void BuildGraph(SkiaEffectGraph graph)
    {
        var wrapper = new SkiaEffectGraphBridge(graph);
        BuildEffectGraph(wrapper);
        ConfigureEffectGraph(wrapper);
    }

    private sealed class SkiaEffectGraphBridge : CanvasEffectGraph
    {
        private readonly SkiaEffectGraph _graph;

        public SkiaEffectGraphBridge(SkiaEffectGraph graph) => _graph = graph;

        public void RegisterOutputNode(object node) => _graph.RegisterOutputNode((IGraphicsEffectSource)node);
    }
}

/// <summary>
/// ComputeSharp's generic pixel shader pass. Win2D's own <c>Microsoft.Graphics.Canvas.Effects.PixelShaderEffect</c>
/// is not generic, so this is the only generic candidate for files that import both namespaces — the same
/// shape the Windows build has.
/// </summary>
public class PixelShaderEffect<T> : Microsoft.Graphics.Canvas.Effects.SkiaPixelShaderEffect<T>
    where T : unmanaged
{
}
