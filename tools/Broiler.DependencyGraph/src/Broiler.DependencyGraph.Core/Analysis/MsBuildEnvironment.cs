using Microsoft.Build.Locator;

namespace Broiler.DependencyGraph.Core.Analysis;

public static class MsBuildEnvironment
{
    private static readonly object Gate = new();
    private static bool _initialized;
    private static VisualStudioInstance? _instance;

    public static VisualStudioInstance? Instance => _instance;
    public static string? MsBuildVersion => _instance?.Version.ToString();
    public static string? DotNetSdkPath => _instance?.MSBuildPath;

    public static void EnsureRegistered()
    {
        lock (Gate)
        {
            if (_initialized)
                return;

            if (MSBuildLocator.IsRegistered)
            {
                _initialized = true;
                return;
            }

            if (MSBuildLocator.CanRegister)
            {
                var instances = MSBuildLocator.QueryVisualStudioInstances()
                    .OrderByDescending(i => i.Version)
                    .ToList();

                if (instances.Count > 0)
                {
                    _instance = instances[0];
                    MSBuildLocator.RegisterInstance(_instance);
                }
                else
                {
                    _instance = MSBuildLocator.RegisterDefaults();
                }
            }

            _initialized = true;
        }
    }
}
