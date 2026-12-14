using System;
using System.Runtime.Versioning;
using Broiler.Launcher.Cli;
using Broiler.Native.Windows;

namespace Broiler.Launcher.Windows;

[SupportedOSPlatform("windows7.0")]
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (WindowsMachineInstallBroker.TryHandle(args, out int machineExitCode)) return machineExitCode;
        _ = WindowNative.SetProcessDpiAwarenessContext(new nint(-4)); // PER_MONITOR_AWARE_V2

        // CLI support for directly launching apps or listing apps
        if (args.Length > 0 && LauncherCliHandler.TryHandleCli(args, out int exitCode))
        {
            return exitCode;
        }

        try
        {
            using var window = new LauncherWindow();
            return window.Run();
        }
        catch (Exception error)
        {
            _ = WindowNative.MessageBox(0, error.ToString(), "Broiler Platform Suite", 0x10);
            return 1;
        }
    }
}
