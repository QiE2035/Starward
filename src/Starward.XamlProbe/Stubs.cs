global using Starward.Language;
using System;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Starward.Features;
using Starward.Setup.Core;
using System.Threading;
using System.Threading.Tasks;

namespace Starward
{

public static class AppConfig
    {
        public static string AppVersion => "0.19.3";

        public static bool EnablePreviewRelease { get; set; }

        public static ILogger<T> GetLogger<T>() where T : class => NullLogger<T>.Instance;

        public static T GetService<T>() where T : class => throw new NotSupportedException();
    }
}

namespace Starward.Features.Setting
{
    public sealed partial class AdvancedSetting : PageBase { }
    public sealed partial class DownloadSetting : PageBase { }
    public sealed partial class FileManageSetting : PageBase { }
    public sealed partial class GamepadControlSetting : PageBase { }
    public sealed partial class GeneralSetting : PageBase { }
    public sealed partial class HotkeySetting : PageBase { }
    public sealed partial class ScreenshotSetting : PageBase { }
    public sealed partial class ToolboxSetting : PageBase { }
}

namespace Starward.Features.Update
{
    internal class UpdateService
    {
        public Task<ReleaseInfoDetail> GetLatestVersionAsync(CancellationToken cancellation = default) => throw new NotSupportedException();
    }

    public sealed class UpdateWindow
    {
        public ReleaseInfoDetail? NewVersion { get; set; }
        public void Activate() { }
    }
}
