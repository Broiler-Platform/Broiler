using Broiler.Graphics.Geometry;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
using Broiler.Launcher.Models;
using Broiler.Launcher.Services;
using Broiler.Launcher.UI;
using Broiler.Launcher.Installation;
using Broiler.Launcher.Services.Boss;
using Broiler.UI;
using Xunit;

namespace Broiler.Launcher.Tests;

public partial class LauncherViewTests
{
    private sealed class MockLauncherService : IAppLauncherService
    {
        public System.Collections.Generic.IReadOnlyList<BroilerAppInfo> Apps { get; } = BroilerAppInfo.CreateDefaultSuite();
        public BroilerAppInfo? LastLaunchedApp { get; private set; }
        public int LaunchCount { get; private set; }
        public bool IsAvailable { get; set; } = true;
        public bool IsWindows { get; set; } = true;
        public LauncherSettings Settings { get; set; } = new();

        public void UpdateSettings(LauncherSettings settings) => Settings = settings;

        public AppResolution AutoDetect(BroilerAppInfo app, string? baseDirectory = null) =>
            AppResolution.Available("/fake/path/" + app.WindowsExeName);

        public AppResolution ResolveApp(BroilerAppInfo app, string? baseDirectory = null) =>
            IsAvailable ? AppResolution.Available("/fake/path/" + app.WindowsExeName) : AppResolution.NotFound();

        public LaunchResult LaunchApp(BroilerAppInfo app, string? arguments = null, string? baseDirectory = null)
        {
            LastLaunchedApp = app;
            LaunchCount++;
            return LaunchResult.Success(1234, $"Launched {app.Title}", "/fake/path/" + app.WindowsExeName);
        }
    }

    [Fact]
    public void LauncherView_CardBackgroundDoesNotLaunch()
    {
        var mockService = new MockLauncherService();
        var view = new LauncherView(mockService);

        view.Measure(new BSize(840, 560));
        view.Arrange(new BRect(0, 0, 840, 560));

        // Click on the first card (Browser, top-left)
        // From ArrangeCore, cards are located below header (~Y=100)
        var clickEvent = UiInputEvent.FromMouseButton(new MouseButtonEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("test"), new InputTimestamp(1, 1000, "test"), 1),
            InputPoint.ClientDeviceIndependentPixels(100, 150),
            MouseButtons.Left,
            MouseButton.Left,
            MouseButtonTransition.Up,
            InputEventSource.Synthetic));

        bool handled = view.DispatchInput(clickEvent);

        Assert.False(handled);
        Assert.Null(mockService.LastLaunchedApp);
        Assert.Equal(0, mockService.LaunchCount);
    }

    [Fact]
    public void LauncherView_CtrlShortcuts_LaunchApplications()
    {
        var mockService = new MockLauncherService();
        var view = new LauncherView(mockService);

        view.Measure(new BSize(840, 560));
        view.Arrange(new BRect(0, 0, 840, 560));

        // Press Ctrl+3 for Writer (0: Browser, 1: Mail, 2: Writer)
        var keyEvent = UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("test"), new InputTimestamp(1, 1000, "test"), 1),
            KeyboardKey.FromName("3"),
            KeyboardKeyTransition.Down,
            KeyboardModifierState.Control,
            0x33,
            0,
            0,
            false,
            false,
            KeyboardKeyLocation.Standard,
            InputEventSource.Synthetic));

        bool handled = view.DispatchInput(keyEvent);

        Assert.True(handled);
        Assert.NotNull(mockService.LastLaunchedApp);
        Assert.Equal(BroilerAppId.Writer, mockService.LastLaunchedApp.Id);
    }

    [Fact]
    public void LaunchButton_Click_LaunchesOnlyOnce()
    {
        var mockService = new MockLauncherService();
        var view = new LauncherView(mockService);

        view.Measure(new BSize(840, 560));
        view.Arrange(new BRect(0, 0, 840, 560));

        var button = System.Linq.Enumerable.First(System.Linq.Enumerable.OfType<Broiler.UI.Button.Standard.StandardSplitButton>(view.Children), b => b.Text.Contains("Browser"));
        button.Primary.Click();

        Assert.Equal(1, mockService.LaunchCount);
    }

    [Fact]
    public void LaunchButton_RapidDoubleClick_IsDebouncedToSingleLaunch()
    {
        var mockService = new MockLauncherService();
        var view = new LauncherView(mockService);

        view.Measure(new BSize(840, 560));
        view.Arrange(new BRect(0, 0, 840, 560));

        var button = System.Linq.Enumerable.First(System.Linq.Enumerable.OfType<Broiler.UI.Button.Standard.StandardSplitButton>(view.Children), b => b.Text.Contains("Writer"));
        button.Primary.Click();
        button.Primary.Click(); // rapid second click

        Assert.Equal(1, mockService.LaunchCount);
        Assert.Equal(BroilerAppId.Writer, mockService.LastLaunchedApp?.Id);
    }

    [Fact]
    public void MissingProductKeepsDisclosureEnabledAndRefreshUpdatesPrimary()
    {
        var service = new MockLauncherService { IsAvailable = false };
        using var view = new LauncherView(service);
        var split = System.Linq.Enumerable.First(System.Linq.Enumerable.OfType<Broiler.UI.Button.Standard.StandardSplitButton>(view.Children));
        Assert.False(split.IsPrimaryEnabled);
        Assert.True(split.IsMenuEnabled);
        split.Primary.Click();
        split.Trigger.Click();
        Assert.True(split.IsExpanded);
        Assert.Equal(0, service.LaunchCount);
        service.IsAvailable = true;
        view.RefreshApps();
        Assert.True(split.IsPrimaryEnabled);
    }

    [Fact]
    public void AdditionalActionsDoNotOfferUnimplementedOperations()
    {
        using var view = new LauncherView(new MockLauncherService());
        foreach (var split in System.Linq.Enumerable.OfType<Broiler.UI.Button.Standard.StandardSplitButton>(view.Children))
        {
            Assert.Equal("Install for user", split.Menu.Items[0].Text);
            Assert.Equal("Install for all", split.Menu.Items[1].Text);
            Assert.Equal("Start BOSS", split.Menu.Items[2].Text);
            Assert.All(System.Linq.Enumerable.Take(split.Menu.Items, 2), item => Assert.False(item.IsEnabled));
            Assert.True(split.Menu.Items[2].IsEnabled);
            Assert.Equal("launcher.settings", split.Menu.Items[5].CommandName);
            Assert.True(split.Menu.Items[5].IsEnabled);
        }
    }

    [Fact]
    public async Task InstallationLocksOnlySelectedProductAndAllowsCancellation()
    {
        var launcher = new MockLauncherService();
        var installation = new ControlledInstaller();
        using var view = new LauncherView(launcher, installation);
        await view.RefreshInstallationActionsAsync();
        var splits = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<Broiler.UI.Button.Standard.StandardSplitButton>(view.Children));
        Assert.True(splits[0].Menu.Items[0].IsEnabled);
        var operation = view.InstallProductAsync(BroilerAppId.Browser, InstallScope.User);
        Assert.False(splits[0].IsPrimaryEnabled);
        Assert.False(splits[0].Menu.Items[1].IsEnabled);
        Assert.True(splits[0].Menu.Items[3].IsEnabled);
        Assert.True(splits[1].IsPrimaryEnabled);
        view.LaunchById(BroilerAppId.Browser);
        Assert.Equal(0, launcher.LaunchCount);
        await view.InstallProductAsync(BroilerAppId.Browser, InstallScope.Machine);
        Assert.Equal(1, installation.Calls);
        view.CancelInstallation(BroilerAppId.Browser);
        await operation;
        Assert.True(splits[0].IsPrimaryEnabled);
        Assert.False(splits[0].Menu.Items[3].IsEnabled);
    }

    [Fact]
    public async Task AdministratorHandoffDisablesCancellationAndRefreshesAfterCompletion()
    {
        var launcher = new MockLauncherService { IsAvailable = false };
        var installation = new ControlledInstaller();
        using var view = new LauncherView(launcher, installation);
        var split = System.Linq.Enumerable.First(System.Linq.Enumerable.OfType<Broiler.UI.Button.Standard.StandardSplitButton>(view.Children));
        var operation = view.InstallProductAsync(BroilerAppId.Browser, InstallScope.Machine);
        installation.Progress!.Report(new("Administrator installation", null, false));
        Assert.False(split.Menu.Items[3].IsEnabled);
        view.CancelInstallation(BroilerAppId.Browser);
        Assert.False(installation.Token.IsCancellationRequested);
        launcher.IsAvailable = true;
        installation.Completion.SetResult(new(true, "Installed for all users."));
        await operation;
        Assert.True(split.IsPrimaryEnabled);
    }

    [Fact]
    public async Task SharedBossActionWorksWhenSelectedProductsAreMissingAndChangesToOpen()
    {
        var boss = new FakeBossController();
        using var view = new LauncherView(new MockLauncherService { IsAvailable = false }, new ControlledInstaller(), boss);
        await view.StartBossAsync();
        Assert.Equal(1, boss.Starts);
        foreach (var split in System.Linq.Enumerable.OfType<Broiler.UI.Button.Standard.StandardSplitButton>(view.Children))
        {
            Assert.False(split.IsPrimaryEnabled);
            Assert.Equal("Open BOSS", split.Menu.Items[2].Text);
            Assert.Equal("office.boss.open", split.Menu.Items[2].CommandName);
            Assert.True(split.Menu.Items[2].IsEnabled);
        }
        await view.StopBossAsync();
        Assert.Equal(1, boss.Stops);
    }

    [Fact]
    public async Task LauncherView_OnLinux_LaunchesAndInstallsMail()
    {
        var mockService = new MockLauncherService { IsWindows = false };
        var installation = new ControlledInstaller();
        using var view = new LauncherView(mockService, installation, new FakeBossController());
        await view.RefreshInstallationActionsAsync();

        int mailIndex = mockService.Apps.ToList().FindIndex(app => app.Id == BroilerAppId.Mail);
        view.LaunchByIndex(mailIndex);
        Assert.Equal(BroilerAppId.Mail, mockService.LastLaunchedApp?.Id);

        var pending = view.InstallProductAsync(BroilerAppId.Mail, InstallScope.User);
        Assert.Equal("mail", installation.ProductId);
        installation.Completion.SetResult(new(true, "Installed Mail."));
        await pending;
    }

    [Fact]
    public async Task BossInstallationTargetsBossRatherThanTheSelectedDesktopApp()
    {
        var installation = new ControlledInstaller();
        using var view = new LauncherView(new MockLauncherService(), installation, new FakeBossController());
        var pending = view.InstallBossAsync(InstallScope.Machine);
        Assert.Equal("boss", installation.ProductId);
        Assert.Equal(InstallScope.Machine, installation.Scope);
        installation.Completion.SetResult(new(true, "Installed BOSS."));
        await pending;
    }

    private sealed class FakeBossController : IBossController
    {
        public int Starts, Stops;
        public BossState Current { get; private set; } = new(BossStatus.Stopped, "Stopped");
        public event Action<BossState>? StateChanged;
        public Task<BossState> StartAsync(CancellationToken token = default)
        {
            Starts++; Current = new(BossStatus.Running, "Ready", new Uri("http://127.0.0.1:5555/"), true);
            StateChanged?.Invoke(Current); return Task.FromResult(Current);
        }
        public Task<BossState> StopAsync(CancellationToken token = default)
        {
            Stops++; Current = new(BossStatus.Stopped, "Stopped"); StateChanged?.Invoke(Current); return Task.FromResult(Current);
        }
        public Task<BossState> RefreshAsync(CancellationToken token = default) => Task.FromResult(Current);
        public Task<BossState> OpenBrowserAsync(CancellationToken token = default) => Task.FromResult(Current);
        public void OpenLog() { }
        public void Dispose() { }
    }

    [Fact]
    public async Task LauncherView_OnlineDownloadMode_EnablesDownloadAndStartInBothScopesWithoutDemoFlag()
    {
        var mockService = new MockLauncherService { IsAvailable = false, IsWindows = true };
        var installer = new ControlledInstaller { RequiresDownload = true };
        using var view = new LauncherView(mockService, installer, new FakeBossController());
        await view.RefreshInstallationActionsAsync();

        var splits = Splits(view);
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal("Download & start", splits[i].Text);
            Assert.True(splits[i].IsPrimaryEnabled);
            Assert.Equal("Download & install for user", splits[i].Menu.Items[0].Text);
            Assert.True(splits[i].Menu.Items[0].IsEnabled);
            Assert.Equal("Download & install for all", splits[i].Menu.Items[1].Text);
            Assert.True(splits[i].Menu.Items[1].IsEnabled);
        }
    }

    [Theory]
    [InlineData(640, 480)]
    [InlineData(1280, 960)]
    public void LauncherView_FiveProductCards_ArrangeInTwoColumnsWithoutOverlap(double width, double height)
    {
        var mockService = new MockLauncherService();
        using var view = new LauncherView(mockService, new ControlledInstaller(), new FakeBossController());
        view.Measure(new BSize(width, height));
        view.Arrange(new BRect(0, 0, width, height));

        var rects = (List<BRect>)typeof(LauncherView).GetField("_cardRects", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(view)!;
        Assert.Equal(5, rects.Count);
        for (int i = 0; i < rects.Count; i++)
        {
            Assert.False(rects[i].IsEmpty);
            Assert.True(rects[i].Width > 200);
            Assert.True(rects[i].Height >= 90);
            Assert.True(rects[i].Right <= width);
            Assert.True(rects[i].Bottom <= height - 32 + 0.01);
            for (int j = i + 1; j < rects.Count; j++)
            {
                bool overlaps = rects[i].X < rects[j].Right && rects[i].Right > rects[j].X &&
                                rects[i].Y < rects[j].Bottom && rects[i].Bottom > rects[j].Y;
                Assert.False(overlaps, $"Card {i} and card {j} overlap at {width}x{height}");
            }
        }
        // Two-column layout puts cards 0 & 1 on the same row and cards 2 & 3 on row 2.
        Assert.Equal(rects[0].Y, rects[1].Y);
        Assert.True(rects[1].X > rects[0].Right);
        Assert.True(rects[2].Y > rects[0].Bottom);
    }

    private sealed class ControlledInstaller : IProductInstallationService
    {
        public bool RequiresDownload;
        public int Calls;
        public IProgress<InstallProgress>? Progress;
        public CancellationToken Token;
        public string? ProductId;
        public InstallScope Scope;
        public TaskCompletionSource<InstallResult> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<InstallAvailability> GetAvailabilityAsync(string productId, InstallScope scope, CancellationToken token = default) =>
            Task.FromResult(new InstallAvailability(true,
                scope == InstallScope.User
                    ? (RequiresDownload ? "Download & install for user" : "Install")
                    : (RequiresDownload ? "Download & install for all" : "Install"),
                new(productId, scope, InstallationState.NotInstalled),
                RequiresDownload));
        public Task<InstallResult> InstallAsync(string productId, InstallScope scope, IProgress<InstallProgress>? progress = null, CancellationToken token = default)
        {
            Calls++;
            ProductId = productId;
            Scope = scope;
            Progress = progress;
            Token = token;
            return Completion.Task.WaitAsync(token);
        }
    }
}
