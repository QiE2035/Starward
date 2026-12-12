using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;

namespace Scighost.WinUI.ImageEx;

/// <summary>
/// Compatibility implementation of the Scighost.WinUI <c>ImageEx</c> control.
/// It keeps the public surface used by Starward so the 181 existing XAML usages
/// do not need to change when the package is dropped on Linux.
/// </summary>
public partial class ImageEx : Control
{
    public ImageEx()
    {
        DefaultStyleKey = typeof(ImageEx);
        Loaded += (_, _) => UpdateImage();
    }

    /// <summary>
    /// The template parts are only looked up in Loaded, but a virtualizing panel can apply the template after the
    /// first Loaded pass; without this the control stays blank until its source changes again.
    /// </summary>
    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        UpdateImage();
    }

    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(object), typeof(ImageEx), new PropertyMetadata(null, OnSourceChanged));

    public object? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public static readonly DependencyProperty PlaceholderSourceProperty = DependencyProperty.Register(
        nameof(PlaceholderSource), typeof(ImageSource), typeof(ImageEx), new PropertyMetadata(null));

    public ImageSource? PlaceholderSource
    {
        get => (ImageSource?)GetValue(PlaceholderSourceProperty);
        set => SetValue(PlaceholderSourceProperty, value);
    }

    public static readonly DependencyProperty StretchProperty = DependencyProperty.Register(
        nameof(Stretch), typeof(Stretch), typeof(ImageEx), new PropertyMetadata(Stretch.Uniform));

    public Stretch Stretch
    {
        get => (Stretch)GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    public static readonly DependencyProperty PlaceholderStretchProperty = DependencyProperty.Register(
        nameof(PlaceholderStretch), typeof(Stretch), typeof(ImageEx), new PropertyMetadata(Stretch.Uniform));

    public Stretch PlaceholderStretch
    {
        get => (Stretch)GetValue(PlaceholderStretchProperty);
        set => SetValue(PlaceholderStretchProperty, value);
    }

    public static readonly DependencyProperty NineGridProperty = DependencyProperty.Register(
        nameof(NineGrid), typeof(Thickness), typeof(ImageEx), new PropertyMetadata(default(Thickness)));

    public Thickness NineGrid
    {
        get => (Thickness)GetValue(NineGridProperty);
        set => SetValue(NineGridProperty, value);
    }

    public event EventHandler<ImageExOpenedEventArgs>? ImageExOpened;

    public event EventHandler<Exception>? ImageExFailed;

    private CancellationTokenSource? _loadCancellation;

    private BitmapImage? _hookedBitmap;

    private CancellationToken _loadToken;

    /// <summary>
    /// Set once the current load has reached a terminal state, so the two completion paths
    /// (the bitmap's own <see cref="BitmapImage.ImageOpened"/> and the template image's
    /// <see cref="Image.ImageOpened"/>) raise <c>Loaded</c> and <see cref="ImageExOpened"/> only once.
    /// </summary>
    private bool _loadCompleted;

    /// <summary>
    /// Decoded height/width ratio, 0 while the frame size is unknown. Used as the fallback box when the parent
    /// constrains only the width — see <see cref="MeasureOverride(Size)"/>.
    /// </summary>
    private double _pixelAspect;

    /// <summary>
    /// The box this control asks for. The parent's constraint wins in both directions (a tile gives it a
    /// 120x120 cell and expects <c>UniformToFill</c> to crop inside that cell); the bitmap ratio is only the
    /// fallback for the unconstrained direction, because the Skia image pipeline reports a natural size of 0
    /// where WinUI would report the decoded frame.
    /// </summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = ResolveLength(Width, availableSize.Width);
        double height = ResolveLength(Height, availableSize.Height);

        if (double.IsNaN(height))
        {
            height = double.IsNaN(availableSize.Height) && _pixelAspect > 0
                ? width * _pixelAspect
                : availableSize.Height;
        }

        var box = new Size(
            double.IsNaN(width) ? 0 : width,
            double.IsNaN(height) ? 0 : height);

        // The template root still has to be measured inside that box, otherwise the Image is laid out with an
        // infinite constraint and crops nothing.
        base.MeasureOverride(box);
        return box;
    }

    private static double ResolveLength(double explicitLength, double availableLength)
    {
        if (!double.IsNaN(explicitLength))
        {
            return explicitLength;
        }

        return availableLength;
    }

    protected virtual Task<ImageSource?> ProvideCachedResourceAsync(Uri imageUri, CancellationToken token)
        => Task.FromResult<ImageSource?>(null);

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((ImageEx)d).UpdateImage();
    }

    private async void UpdateImage()
    {
        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        _loadCancellation = new CancellationTokenSource();
        var token = _loadCancellation.Token;

        var image = GetTemplateChild("Image") as Image;
        if (image is null)
        {
            // The template has not been applied yet; Loaded will retry.
            return;
        }

        UnhookBitmap();
        _loadCompleted = false;
        VisualStateManager.GoToState(this, "Loading", false);

        try
        {
            var uri = TryGetUri(Source);
            ImageSource? resolved;
            if (uri is null)
            {
                resolved = Source as ImageSource;
            }
            else
            {
                resolved = await ProvideCachedResourceAsync(uri, token).ConfigureAwait(true);
                resolved ??= new BitmapImage(uri);
            }

            token.ThrowIfCancellationRequested();
            if (resolved is null)
            {
                image.Source = null;
                VisualStateManager.GoToState(this, "Unloaded", false);
                return;
            }

            image.Source = resolved;
            if (resolved is BitmapImage bitmap)
            {
                HookBitmap(bitmap, token);
                // A cached file decodes synchronously, so ImageOpened can fire before the handler above is attached.
                // Adopt right here when the size is already known, and let the event cover the asynchronous case.
                AdoptBitmapAspect(bitmap);
                // The template image's ImageOpened is the load completion that actually guarantees pixels: on Skia a
                // BitmapImage taken from the decode cache never raises its own ImageOpened again (the decode finished
                // inside the constructor, before anyone could subscribe), while the Image control still raises one for
                // every source it is given. Without it the control stays in Loading, whose template leaves the Image
                // at opacity 0 — a background that loads fine the first time and stays blank afterwards.
                image.ImageOpened -= InnerImageOpened;
                image.ImageOpened += InnerImageOpened;
            }
            else
            {
                RaiseOpened();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            VisualStateManager.GoToState(this, "Failed", false);
            ImageExFailed?.Invoke(this, ex);
        }
    }

    private void InnerImageOpened(object sender, RoutedEventArgs e)
    {
        if (sender is Image { Source: BitmapImage bitmap } image)
        {
            image.ImageOpened -= InnerImageOpened;
            AdoptBitmapAspect(bitmap);
        }

        CompleteLoad();
    }

    /// <summary>
    /// Moves the control to <c>Loaded</c> and raises <see cref="ImageExOpened"/> for the current load, once.
    /// </summary>
    private void CompleteLoad()
    {
        if (_loadCompleted)
        {
            return;
        }

        _loadCompleted = true;
        UnhookBitmap();
        RaiseOpened();
    }

    private void HookBitmap(BitmapImage bitmap, CancellationToken token)
    {
        _hookedBitmap = bitmap;
        _loadToken = token;
        bitmap.ImageOpened += OnBitmapOpened;
        bitmap.ImageFailed += OnBitmapFailed;
    }

    private void UnhookBitmap()
    {
        if (_hookedBitmap is null)
        {
            return;
        }

        _hookedBitmap.ImageOpened -= OnBitmapOpened;
        _hookedBitmap.ImageFailed -= OnBitmapFailed;
        _hookedBitmap = null;
    }

    private void OnBitmapOpened(object sender, RoutedEventArgs e)
    {
        if (_loadToken.IsCancellationRequested)
        {
            return;
        }

        var decoded = _hookedBitmap;
        AdoptBitmapAspect(decoded);
        CompleteLoad();
    }

    private void OnBitmapFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (_loadToken.IsCancellationRequested)
        {
            return;
        }

        UnhookBitmap();
        _loadCompleted = true;
        VisualStateManager.GoToState(this, "Failed", false);
        ImageExFailed?.Invoke(this, new InvalidOperationException("The image could not be decoded."));
    }

    /// <summary>
    /// Records the decoded frame ratio so <see cref="MeasureOverride(Size)"/> can size an unconstrained
    /// direction. It does not set <see cref="FrameworkElement.Height"/> — writing the height directly made the
    /// control ignore the cell the parent handed it, which is what turned <c>UniformToFill</c> tiles into a
    /// squat strip instead of a cropped 120x120 square.
    /// </summary>
    private void AdoptBitmapAspect(BitmapImage? bitmap)
    {
        if (bitmap is null || bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0)
        {
            return;
        }

        double aspect = (double)bitmap.PixelHeight / bitmap.PixelWidth;
        if (Math.Abs(aspect - _pixelAspect) < 0.0001)
        {
            return;
        }

        _pixelAspect = aspect;
        InvalidateMeasure();
    }

    private void RaiseOpened()
    {
        VisualStateManager.GoToState(this, "Loaded", false);
        ImageExOpened?.Invoke(this, new ImageExOpenedEventArgs());
    }

    private static Uri? TryGetUri(object? value) => value switch
    {
        Uri uri => uri,
        string text when Uri.TryCreate(text, UriKind.RelativeOrAbsolute, out var uri) => uri,
        BitmapImage { UriSource: { } uri } => uri,
        _ => null,
    };
}

public sealed class ImageExOpenedEventArgs : EventArgs
{
}
