// CanvasSwapChainPanel: the XAML host for a CanvasSwapChain.
//
// Responsible for: exposing SwapChain plus CompositionScaleX the way Win2D's panel does, and showing
//                  whatever the chain presents, so upstream XAML that names the control compiles and
//                  the HDR luminance preview has somewhere to draw.
// Not responsible for: GPU compositing — presenting copies the raster surface into a child image.
// Update when: upstream starts using panel members that are not listed here.

using System;
using System.IO;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using SkiaSharp;

namespace Microsoft.Graphics.Canvas.UI.Xaml;

/// <summary>Win2D <c>CanvasSwapChainPanel</c>.</summary>
public sealed class CanvasSwapChainPanel : Grid
{
    private CanvasSwapChain? _swapChain;
    private readonly Image _image = new() { Stretch = Stretch.Fill };

    public CanvasSwapChainPanel()
    {
        Children.Add(_image);
    }

    public CanvasSwapChain? SwapChain
    {
        get => _swapChain;
        set
        {
            if (ReferenceEquals(_swapChain, value))
            {
                return;
            }

            if (_swapChain is not null)
            {
                _swapChain.Presented -= OnSwapChainPresented;
            }

            _swapChain = value;

            if (_swapChain is not null)
            {
                _swapChain.Presented += OnSwapChainPresented;
            }

            UpdateImage();
        }
    }

    /// <summary>Matches Win2D: the scale the panel is composed at, used to pick a swap chain DPI.</summary>
    public float CompositionScaleX => (float)(XamlRoot?.RasterizationScale ?? 1.0);

    public float CompositionScaleY => (float)(XamlRoot?.RasterizationScale ?? 1.0);

    /// <summary>Win2D ships this so callers can drop the panel from the tree before releasing it.</summary>
    public void RemoveFromVisualTree()
    {
        if (Parent is Panel parent)
        {
            parent.Children.Remove(this);
        }
    }

    private void OnSwapChainPresented(object? sender, EventArgs e) => UpdateImage();

    private void UpdateImage()
    {
        if (_swapChain is null)
        {
            _image.Source = null;
            return;
        }

        using SKImage snapshot = _swapChain.Snapshot();
        using SKData data = snapshot.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(data.ToArray());
        var bitmap = new BitmapImage();
        bitmap.SetSource(stream.AsRandomAccessStream());
        _image.Source = bitmap;
    }
}
