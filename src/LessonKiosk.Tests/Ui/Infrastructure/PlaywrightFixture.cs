using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Infrastructure;

public class PlaywrightFixture : IAsyncLifetime
{
    public IPlaywright PlaywrightInstance { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    public string WorkspaceRoot { get; }
    public string KioskHtmlPath { get; }
    public string AdminHtmlPath { get; }

    public PlaywrightFixture()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var current = new DirectoryInfo(baseDir);
        while (current != null && !File.Exists(Path.Combine(current.FullName, "LessonKiosk.sln")))
        {
            current = current.Parent;
        }

        WorkspaceRoot = current?.FullName ?? @"C:\Users\temporary\Desktop\shma'ata";
        KioskHtmlPath = Path.Combine(WorkspaceRoot, "ui", "kiosk", "index.html");
        AdminHtmlPath = Path.Combine(WorkspaceRoot, "ui", "admin", "index.html");
    }

    public async Task InitializeAsync()
    {
        PlaywrightInstance = await Playwright.CreateAsync();
        Browser = await PlaywrightInstance.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true,
            Args = new[] { "--no-sandbox", "--disable-web-security", "--allow-file-access-from-files" }
        });
    }

    public async Task DisposeAsync()
    {
        if (Browser != null)
        {
            await Browser.CloseAsync();
            await Browser.DisposeAsync();
        }
        PlaywrightInstance?.Dispose();
    }
}
