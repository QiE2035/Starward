global using Starward.Language;

using System;
using Starward.Features.RPC;
using Starward.Linux.Hosting;
using Starward.Linux.Platform;

namespace Starward;

/// <summary>
/// Process entry point.
/// </summary>
/// <remarks>
/// Linux only: the WinUI entry point (<c>Microsoft.UI.Xaml.Application.Start</c>) and its WinRT COM
/// wrapper initialisation do not exist on the Uno Skia host, so the process boots through
/// <see cref="LinuxEntryPoint"/> instead. The Windows-specific startup modes (activation redirect,
/// <c>startgame</c>) went with it. <c>rpc</c> stays: <see cref="RpcService"/> starts this same
/// executable as a child process, and that child hands straight to <see cref="RpcRunner"/>.
/// </remarks>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        AppConfig.IsWidgetProviderProcess = args.Length > 0 && args[0] is "-WidgetComServer";

        // Directories, file log and database must exist before AppConfig reads the config file.
        LinuxStartup.Initialize();
        AppConfig.CheckEnviroment();

        if (args.Length > 0 && args[0] is "rpc")
        {
            RpcRunner.Run(args);
            return;
        }

        LinuxEntryPoint.Run(args, () => new App());
    }


    private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        string logFile = AppConfig.LogFile;
        if (string.IsNullOrWhiteSpace(logFile))
        {
            string logFolder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Starward", "log");
            System.IO.Directory.CreateDirectory(logFolder);
            logFile = System.IO.Path.Combine(logFolder, $"Starward_{DateTime.Now:yyMMdd}.log");
        }
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Program Crash:");
        sb.AppendLine(e.ExceptionObject.ToString());
        if (e.ExceptionObject is Exception { Data.Count: > 0 } ex)
        {
            foreach (System.Collections.DictionaryEntry item in ex.Data)
            {
                sb.AppendLine($"{item.Key}: {item.Value}");
            }
        }
        using var fs = System.IO.File.Open(logFile, System.IO.FileMode.Append, System.IO.FileAccess.Write, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);
        using var sw = new System.IO.StreamWriter(fs);
        sw.Write(sb);
    }
}
