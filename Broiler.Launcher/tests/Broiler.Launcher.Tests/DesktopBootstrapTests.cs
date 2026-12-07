using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Broiler.Launcher.Installation;
using Xunit;

namespace Broiler.Launcher.Tests;

public sealed class DesktopBootstrapTests
{
    [Fact]
    public void Bootstrap_is_an_explicit_demo_profile()
        => Assert.True(!OfficeBuild.IsBootstrapDemo || OfficeBuild.IsDemo);

    [Fact]
    public async Task Missing_demo_archive_can_only_be_downloaded_by_bootstrap_build()
    {
        string root = Path.Combine(Path.GetTempPath(), "broiler-bootstrap-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            byte[] payload = [1, 2, 3, 4];
            var component = new OfficeComponent("writer", "0.1.0-preview.16", "win-x64", "Writer.zip", payload.Length,
                Convert.ToHexStringLower(SHA256.HashData(payload)), "zip", "Broiler.Writer.Windows.exe", "native", "self-contained");
            var release = new OfficeRelease(1, "0.1.0-demo.6", "preview", "office-v0.1.0-demo.6", new string('a', 40), "0.1.0-demo.1", [component]) { Demo = true };
            File.WriteAllText(Path.Combine(root, "office-release.json"), JsonSerializer.Serialize(release, OfficeJson.Options));
            var source = new BundledOfficePackageSource(root, new OfficeReleaseVerifier(new Dictionary<string, string>(), "0.1.0-demo.6", allowUnsignedDemo: true));
            var package = new VerifiedPackage(release, component, Path.Combine(root, component.Asset));
            using var client = new HttpClient(new BytesHandler(payload));
            var downloader = new OfficePackageDownloader(client, Path.Combine(root, "cache"));
            if (!OfficeBuild.IsBootstrapDemo)
            {
                Assert.Throws<InvalidDataException>(() => source.Read("writer"));
                await Assert.ThrowsAsync<InvalidDataException>(() => downloader.EnsureArchiveAsync(package));
                return;
            }
            Assert.Equal(component, source.Read("writer").Component);
            var downloaded = await downloader.EnsureArchiveAsync(package);
            Assert.Equal(payload, File.ReadAllBytes(downloaded.ArchivePath));
            var badComponent = component with { Sha256 = new string('0', 64) };
            await Assert.ThrowsAsync<InvalidDataException>(() => downloader.EnsureArchiveAsync(package with { Component = badComponent }));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task Signed_online_suite_manifest_downloads_without_demo_flags_and_supports_both_scopes()
    {
        string root = Path.Combine(Path.GetTempPath(), "broiler-online-suite-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            byte[] payload = [5, 6, 7, 8];
            using var rsa = RSA.Create(3072);
            string publicKey = rsa.ExportSubjectPublicKeyInfoPem();
            var component = new OfficeComponent("mail", "0.1.0-preview.1", "win-x64",
                "Broiler.Mail-0.1.0-preview.1-win-x64-self-contained.zip", payload.Length,
                Convert.ToHexStringLower(SHA256.HashData(payload)), "zip", "Broiler.Mail.Windows.exe", "native", "native-aot")
            {
                SourceRepository = "Broiler-Platform/Broiler.Mail",
                SourceTag = "mail-v0.1.0-preview.1",
            };
            var release = new OfficeRelease(1, "0.1.0-bluebird.0", "preview", "suite-v0.1.0-bluebird.0",
                new string('c', 40), "0.1.0-bluebird.0", [component])
            {
                SuiteVersion = "0.1.0-bluebird.0",
                Codename = "Bluebird",
                Demo = false,
                Online = true,
            };
            byte[] manifest = OfficeJson.SerializeToUtf8Bytes(release);
            var sig = new ReleaseSignature(1, "bluebird-test",
                Convert.ToBase64String(rsa.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)));
            File.WriteAllBytes(Path.Combine(root, OfficeCatalog.SuiteManifestFileName), manifest);
            File.WriteAllBytes(Path.Combine(root, OfficeCatalog.SuiteSignatureFileName), OfficeJson.SerializeToUtf8Bytes(sig));

            var verifier = new OfficeReleaseVerifier(new Dictionary<string, string> { ["bluebird-test"] = publicKey }, "0.1.0-bluebird.0");
            var source = new BundledOfficePackageSource(root, verifier);
            var paths = new OfficeInstallPaths(Path.Combine(root, "user"), Path.Combine(root, "machine"));
            var service = new ProductInstallationService(source, paths, new NoopMachineBroker(), platformSupported: true);

            var userAvail = await service.GetAvailabilityAsync("mail", InstallScope.User);
            var machineAvail = await service.GetAvailabilityAsync("mail", InstallScope.Machine);
            Assert.True(userAvail.CanInstall, userAvail.Reason);
            Assert.True(userAvail.RequiresDownload);
            Assert.Equal("Download & install for user", userAvail.Reason);
            Assert.True(machineAvail.CanInstall, machineAvail.Reason);
            Assert.True(machineAvail.RequiresDownload);
            Assert.Equal("Download & install for all", machineAvail.Reason);

            var package = source.Read("mail");
            Assert.Equal(
                "https://github.com/Broiler-Platform/Broiler.Mail/releases/download/mail-v0.1.0-preview.1/Broiler.Mail-0.1.0-preview.1-win-x64-self-contained.zip",
                OfficePackageDownloader.DownloadUri(package.Release, package.Component).AbsoluteUri);
            using var client = new HttpClient(new AnyUriBytesHandler(payload));
            var downloaded = await new OfficePackageDownloader(client, Path.Combine(root, "cache")).EnsureArchiveAsync(package);
            Assert.Equal(payload, File.ReadAllBytes(downloaded.ArchivePath));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private sealed class NoopMachineBroker : IMachineInstallBroker
    {
        public Task<InstallResult> InstallAsync(string productId, string packageDirectory, IProgress<InstallProgress>? progress, CancellationToken token) =>
            Task.FromResult(new InstallResult(true, "ok"));
    }

    private sealed class AnyUriBytesHandler(byte[] payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) });
    }

    [Fact]
    public void Product_URL_uses_pinned_provenance_and_legacy_manifest_defaults()
    {
        var component = new OfficeComponent("writer", "0.1.0-preview.16", "win-x64",
            "Broiler.Writer-0.1.0-preview.16-win-x64-self-contained.zip", 1, new string('a', 64), "zip", "Broiler.Writer.Windows.exe", "native", "self-contained");
        var release = new OfficeRelease(1, "0.1.0-demo.6", "preview", "office-v0.1.0-demo.6", new string('b', 40), "0.1.0-demo.1", [component]) { Demo = true };
        string expected = OfficeBuild.IsBootstrapDemo
            ? "https://github.com/Broiler-Platform/Broiler.Writer/releases/download/writer-v0.1.0-preview.16/" + component.Asset
            : "https://github.com/Broiler-Platform/Broiler/releases/download/office-v0.1.0-demo.6/" + component.Asset;
        Assert.Equal(expected, OfficePackageDownloader.DownloadUri(release, component).AbsoluteUri);
        var pinned = component with { SourceRepository = "Broiler-Platform/Broiler.Writer", SourceTag = "writer-v0.1.0-preview.16" };
        Assert.Equal(expected, OfficePackageDownloader.DownloadUri(release, pinned).AbsoluteUri);
        Assert.Throws<InvalidDataException>(() => OfficePackageDownloader.DownloadUri(release, pinned with { SourceRepository = "Other/Repo" }));
        Assert.Throws<InvalidDataException>(() => OfficePackageDownloader.DownloadUri(release, pinned with { SourceTag = "writer-v0.1.0-preview.17" }));
        Assert.Contains("/Broiler/releases/download/office-v", OfficePackageDownloader.DownloadUri(release with { Demo = false }, pinned).AbsoluteUri);
    }

    private sealed class BytesHandler(byte[] payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.StartsWith("https://github.com/Broiler-Platform/Broiler.Writer/releases/download/writer-v0.1.0-preview.16/", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) });
        }
    }
}
