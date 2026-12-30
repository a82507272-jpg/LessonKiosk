using System;
using Microsoft.Web.WebView2.Core;
using LessonKiosk.Presentation;
using Xunit;

namespace LessonKiosk.Tests;

public class WebViewHostTests
{
    [Theory]
    [InlineData("https://ui.kiosk/kiosk/index.html", WebViewHost.NavigationTarget.Kiosk)]
    [InlineData("https://ui.kiosk/kiosk/", WebViewHost.NavigationTarget.Kiosk)]
    [InlineData("https://ui.kiosk/kiosk", WebViewHost.NavigationTarget.Kiosk)]
    [InlineData("https://ui.kiosk/", WebViewHost.NavigationTarget.Kiosk)]
    [InlineData("https://ui.kiosk/admin/index.html", WebViewHost.NavigationTarget.Admin)]
    [InlineData("https://ui.kiosk/admin/", WebViewHost.NavigationTarget.Admin)]
    [InlineData("https://ui.kiosk/admin", WebViewHost.NavigationTarget.Admin)]
    [InlineData("about:blank", WebViewHost.NavigationTarget.Internal)]
    [InlineData("data:text/html,<h1>Hello</h1>", WebViewHost.NavigationTarget.Internal)]
    public void ClassifyNavigation_LegitimateTargets_ClassifiedCorrectly(string uri, WebViewHost.NavigationTarget expected)
    {
        var target = WebViewHost.ClassifyNavigation(uri);
        Assert.Equal(expected, target);
    }

    [Theory]
    [InlineData("https://attacker.com/ui/kiosk/")]
    [InlineData("https://attacker.com/kiosk/index.html")]
    [InlineData("https://google.com/?q=/ui/kiosk/")]
    [InlineData("http://ui.kiosk/kiosk/index.html")] // HTTP scheme not allowed
    [InlineData("file:///C:/Windows/explorer.exe")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://ui.kiosk/secret/folder")]
    [InlineData("https://media.kiosk/stream.mp3")] // media streaming host not allowed for top-level navigation
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("not-a-valid-uri")]
    public void ClassifyNavigation_UntrustedOrExternalUrls_AlwaysBlocked(string? uri)
    {
        var target = WebViewHost.ClassifyNavigation(uri);
        Assert.Equal(WebViewHost.NavigationTarget.Blocked, target);
    }

    [Theory]
    [InlineData(CoreWebView2ProcessFailedKind.BrowserProcessExited, 1, WebViewHost.ProcessRecoveryAction.RestartApplication)]
    [InlineData(CoreWebView2ProcessFailedKind.BrowserProcessExited, 10, WebViewHost.ProcessRecoveryAction.RestartApplication)]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessExited, 1, WebViewHost.ProcessRecoveryAction.Reload)]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessExited, 5, WebViewHost.ProcessRecoveryAction.Reload)]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessExited, 6, WebViewHost.ProcessRecoveryAction.AbortTooManyCrashes)]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive, 2, WebViewHost.ProcessRecoveryAction.Reload)]
    [InlineData(CoreWebView2ProcessFailedKind.GpuProcessExited, 3, WebViewHost.ProcessRecoveryAction.Reload)]
    public void DetermineRecoveryAction_HandlesProcessFailuresAppropriately(
        CoreWebView2ProcessFailedKind kind,
        int crashCount,
        WebViewHost.ProcessRecoveryAction expected)
    {
        var action = WebViewHost.DetermineRecoveryAction(kind, crashCount);
        Assert.Equal(expected, action);
    }
}
