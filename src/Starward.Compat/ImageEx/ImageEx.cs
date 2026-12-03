using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Threading;
using System.Threading.Tasks;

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

        UnhookBitmap();
        RaiseOpened();
    }

    private void OnBitmapFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (_loadToken.IsCancellationRequested)
        {
            return;
        }

        UnhookBitmap();
        VisualStateManager.GoToState(this, "Failed", false);
        ImageExFailed?.Invoke(this, new InvalidOperationException("The image could not be decoded."));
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
