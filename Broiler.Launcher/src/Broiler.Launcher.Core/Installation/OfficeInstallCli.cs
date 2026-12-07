using System.Runtime.InteropServices;

namespace Broiler.Launcher.Installation;

public static class OfficeInstallCli
{
    public static bool TryHandle(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 2 && args[0] is "--suite-test-bundle" or "--office-test-bundle") {
            try { NativeLauncherSelfTest.RunBundle(Path.GetFullPath(args[1])); }
            catch (Exception error) { Console.Error.WriteLine(error); exitCode = 1; }
            return true;
        }
        if (args.Length == 1 && args[0] is "--suite-self-test" or "--office-self-test") {
            try { NativeLauncherSelfTest.Run(); }
            catch (Exception error) { Console.Error.WriteLine(error); exitCode = 1; }
            return true;
        }
        if (args.Length == 1 && args[0] is "--suite-package-info" or "--office-package-info")
        {
            var info = new System.Text.Json.Nodes.JsonObject {
                ["suite"] = OfficeCatalog.SuiteName,
                ["codename"] = OfficeCatalog.DefaultCodename,
                ["demo"] = OfficeBuild.IsDemo,
                ["bootstrapDemo"] = OfficeBuild.IsBootstrapDemo,
                ["onlineSuite"] = OfficeBuild.IsOnlineSuite,
                ["allInOne"] = OfficeBuild.IsAllInOne,
                ["includesBrowser"] = OfficeBuild.IncludesBrowser,
                ["nativeAot"] = !System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported,
                ["version"] = typeof(OfficeBuild).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                    .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion,
            };
            Console.WriteLine(info.ToJsonString());
            return true;
        }
        if (args.Length == 0 || args[0] is not (
            "--suite-install" or "--suite-repair" or "--suite-rollback" or "--suite-unregister" or
            "--office-install" or "--office-repair" or "--office-rollback" or "--office-unregister")) return false;
        try
        {
            if ((!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux()) || RuntimeInformation.ProcessArchitecture != Architecture.X64)
                throw new PlatformNotSupportedException($"{OfficeCatalog.SuiteName} installation currently supports Windows x64 and Linux x64.");
            bool needsPackage = args[0] is "--suite-install" or "--suite-repair" or "--office-install" or "--office-repair";
            if (args.Length != 2 && !(needsPackage && args.Length == 4 && args[2] == "--package-directory" && Path.IsPathFullyQualified(args[3])))
                throw new ArgumentException("Usage: --suite-install|--suite-repair <product> [--package-directory <absolute-directory>]; --suite-rollback|--suite-unregister <product>. These commands target user scope.");
            string id = args[1];
            OfficeCatalog.ValidateId(id);
            var installer = new ProductInstaller(OfficeInstallPaths.CreateDefault(), new UserInstallAccess());
            InstallResult result;
            if (needsPackage)
            {
                var source = args.Length == 4 ? new BundledOfficePackageSource(args[3], OfficeReleaseVerifier.CreateDefault()) : BundledOfficePackageSource.CreateDefault();
                var package = ProductInstallationService.PrepareArchiveAsync(source.Read(id), OfficeInstallPaths.CreateDefault(), null, default).GetAwaiter().GetResult();
                bool isRepair = args[0] is "--suite-repair" or "--office-repair";
                result = installer.InstallAsync(package, InstallScope.User, repair: isRepair).GetAwaiter().GetResult();
            }
            else if (args[0] is "--suite-rollback" or "--office-rollback") result = installer.Rollback(id, InstallScope.User);
            else result = installer.Unregister(id, InstallScope.User);
            Console.WriteLine(result.Message);
            exitCode = result.Succeeded ? 0 : 1;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); exitCode = 1; }
        return true;
    }
}
