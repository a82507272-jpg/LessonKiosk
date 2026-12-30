using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LessonKiosk.App;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Presentation;
using LessonKiosk.Presentation.WebBridge;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LessonKiosk.Tests;

public class MainWindowAndEmergencyExitTests : IDisposable
{
    private readonly string _tempDir;

    public MainWindowAndEmergencyExitTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "ShmaataMainWindowTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }
        catch { }
    }

    private static void RunInSta(Action action)
    {
        Exception? ex = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ex = e;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (ex != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex).Throw();
        }
    }

    [Fact]
    public void MainWindow_Constructor_NullPasswordService_ThrowsArgumentNullException()
    {
        RunInSta(() =>
        {
            using var sp = AppBootstrapper.BuildServiceProvider(_tempDir, isDevMode: true);
            var router = sp.GetRequiredService<WebMessageRouter>();
            var gate = sp.GetRequiredService<AdminExitGate>();
            var usb = sp.GetRequiredService<IUsbWatcherService>();
            var copy = sp.GetRequiredService<IFileCopyService>();

            Assert.Throws<ArgumentNullException>(() =>
                new MainWindow(router, gate, usb, copy, adminPasswordService: null!));
        });
    }

    [Fact]
    public void MainWindow_CreatedWithBootstrapper_HasCorrectTitleAndImplementsDisposable()
    {
        RunInSta(() =>
        {
            using var sp = AppBootstrapper.BuildServiceProvider(_tempDir, isDevMode: true);
            var window = sp.GetRequiredService<MainWindow>();

            Assert.NotNull(window);
            Assert.Equal("שמעתא", window.Title);
            Assert.IsAssignableFrom<IDisposable>(window);

            // Dispose should be idempotent
            window.Dispose();
            window.Dispose();
        });
    }

    [Fact]
    public void EmergencyExitDialog_CanBeInstantiated_WithCorrectTitleAndProperties()
    {
        RunInSta(() =>
        {
            var dialog = new EmergencyExitDialog(_ => Task.FromResult(true), null);
            Assert.NotNull(dialog);
            Assert.Equal("יציאת חירום - שמעתא", dialog.Title);
            Assert.True(dialog.Topmost);
            dialog.Close();
        });
    }

    [Fact]
    public void EmergencyExitDialog_NullVerifier_ThrowsArgumentNullException()
    {
        RunInSta(() =>
        {
            Assert.Throws<ArgumentNullException>(() =>
                new EmergencyExitDialog(null!, null));
        });
    }
}
