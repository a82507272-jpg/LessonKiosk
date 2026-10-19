using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Admin;

[Trait("Category", "UI")]
public class B4_AdminRequestsAndLogsTests : UiTestBase
{
    public B4_AdminRequestsAndLogsTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task B4_AdminRequestsAndLogs_CompleteFlow()
    {
        await SetupAndNavigateAdminAsync();

        Page.Dialog += async (_, dialog) =>
        {
            try
            {
                await dialog.AcceptAsync();
            }
            catch
            {
                // Ignored during teardown or dismissed dialog
            }
        };

        // -------------------------------------------------------------
        // שלב 1 [מקורי: B4_01]: טבלת בקשות ממתינות מציגה את הבקשות
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('getPendingRequests', [
                { id: 'req_approve_1', studentName: 'אליהו', originalFileName: 'קובץ1.mp3', requestedTargetFolderPath: 'הלכה', fileSizeBytes: 5000000, submittedAt: '2026-09-05T14:30:00' },
                { id: 'req_reject_1', studentName: 'יוסף', originalFileName: 'קובץ2.mp3', requestedTargetFolderPath: 'עיון', fileSizeBytes: 8000000, submittedAt: '2026-09-05T14:30:00' }
            ]);
            window.__mockBridge.setActionResponse('getLogs', [
                { timestamp: '2026-09-08T10:15:00', level: 'Info', category: 'Copy', message: 'העתקת 3 קבצים הושלמה בהצלחה' },
                { timestamp: '2026-09-08T11:20:00', level: 'Warn', category: 'Security', message: 'ניסיון הזנת סיסמה שגויה לתיקייה' }
            ]);
        }");

        await Page.Locator(".nav-item-lux[data-pane='pane-requests']").ClickAsync();

        var rowApprove = Page.Locator("#admin-requests-tbody tr", new PageLocatorOptions { HasTextString = "אליהו" });
        var rowReject = Page.Locator("#admin-requests-tbody tr", new PageLocatorOptions { HasTextString = "יוסף" });
        await Assertions.Expect(rowApprove).ToBeVisibleAsync();
        await Assertions.Expect(rowReject).ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 2 [מקורי: B4_02]: אישור בקשה מפעיל את פקודת approveRequest
        // -------------------------------------------------------------
        var approveBtn = Page.Locator(".btn-approve-lux[data-id='req_approve_1']");
        await approveBtn.ClickAsync();

        var historyApprove = await GetBridgeHistoryAsync("approveRequest");
        Assert.True(historyApprove.GetArrayLength() > 0);
        var payloadApprove = historyApprove[0].GetProperty("payload");
        Assert.Equal("req_approve_1", payloadApprove.GetProperty("requestId").GetString());

        // -------------------------------------------------------------
        // שלב 3 [מקורי: B4_03]: דחיית בקשה מפעילה את פקודת rejectRequest
        // -------------------------------------------------------------
        var rejectBtn = Page.Locator(".btn-reject-lux[data-id='req_reject_1']");
        await rejectBtn.ClickAsync();

        var historyReject = await GetBridgeHistoryAsync("rejectRequest");
        Assert.True(historyReject.GetArrayLength() > 0);
        var payloadReject = historyReject[0].GetProperty("payload");
        Assert.Equal("req_reject_1", payloadReject.GetProperty("requestId").GetString());

        // -------------------------------------------------------------
        // שלב 4 [מקורי: B4_04]: מעבר ללשונית יומן אירועים (לוגים) וטעינת רשומות
        // -------------------------------------------------------------
        await Page.Locator(".nav-item-lux[data-pane='pane-logs']").ClickAsync();

        var logRow = Page.Locator("#admin-logs-tbody tr", new PageLocatorOptions { HasTextString = "העתקת 3 קבצים הושלמה" });
        await Assertions.Expect(logRow).ToBeVisibleAsync();
    }

    [Fact]
    public async Task B4_AdminRequests_DisplaysNotes_AndSearchesByNote()
    {
        await SetupAndNavigateAdminAsync();

        await Page.EvaluateAsync(@"() => {
            window.__testAppDialogInteractive = true;
            window.__mockBridge.setActionResponse('getPendingRequests', [
                {
                    id: 'req_with_note',
                    studentName: 'שמעון',
                    lessonName: 'שיעור עיון',
                    originalFileName: 'שיעור1.mp3',
                    requestedTargetFolderPath: 'הלכה',
                    fileSizeBytes: 3500000,
                    submittedAt: '2026-09-10T10:00:00',
                    note: 'נא לשים בתיקיית משנה שבת'
                },
                {
                    id: 'req_without_note',
                    studentName: 'ראובן',
                    lessonName: 'שיעור פשט',
                    originalFileName: 'שיעור2.mp3',
                    requestedTargetFolderPath: 'כללי',
                    fileSizeBytes: 2000000,
                    submittedAt: '2026-09-10T11:00:00',
                    note: null
                }
            ]);
        }");

        // מעבר ללשונית בקשות
        await Page.Locator(".nav-item-lux[data-pane='pane-requests']").ClickAsync();

        // אימות שההערה מוצגת בטבלה
        var noteTextElement = Page.Locator("#admin-requests-tbody .req-note-text", new PageLocatorOptions { HasTextString = "נא לשים בתיקיית משנה שבת" });
        await Assertions.Expect(noteTextElement).ToBeVisibleAsync();

        // לחיצה על כפתור צפייה בהערה ובדיקת הצגת הדיאלוג עם תוכן ההערה
        var viewNoteBtn = Page.Locator(".btn-view-note-lux[data-id='req_with_note']");
        await viewNoteBtn.ClickAsync();

        var dialogMessage = Page.Locator(".app-dialog-message");
        await Assertions.Expect(dialogMessage).ToContainTextAsync("נא לשים בתיקיית משנה שבת");

        // סגירת הדיאלוג
        await Page.Locator("#app-dialog-btn-ok").ClickAsync();

        // בדיקת סינון חיפוש לפי תוכן ההערה
        var searchInput = Page.Locator("#req-search-filter");
        await searchInput.FillAsync("משנה שבת");

        var matchingRow = Page.Locator("#admin-requests-tbody tr", new PageLocatorOptions { HasTextString = "שמעון" });
        var nonMatchingRow = Page.Locator("#admin-requests-tbody tr", new PageLocatorOptions { HasTextString = "ראובן" });

        await Assertions.Expect(matchingRow).ToBeVisibleAsync();
        await Assertions.Expect(nonMatchingRow).Not.ToBeVisibleAsync();
    }

    [Fact]
    public async Task B4_AdminRequests_PlayAudio_ShowsPlayerDock_AndControls()
    {
        await SetupAndNavigateAdminAsync();

        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('getPendingRequests', [
                {
                    id: 'req_audio_1',
                    studentName: 'דוד המלך',
                    lessonName: 'תהילים פרק כג',
                    originalFileName: 'psalms_23.mp3',
                    requestedTargetFolderPath: 'תנך',
                    fileSizeBytes: 4200000,
                    submittedAt: '2026-09-15T12:00:00',
                    audioUrl: 'https://media.kiosk/psalms_23.mp3'
                }
            ]);
        }");

        // מעבר ללשונית בקשות
        await Page.Locator(".nav-item-lux[data-pane='pane-requests']").ClickAsync();

        // אימות שכפתור ההשמעה קיים
        var playBtn = Page.Locator(".btn-play-req-lux[data-id='req_audio_1']");
        await Assertions.Expect(playBtn).ToBeVisibleAsync();
        await Assertions.Expect(playBtn).ToContainTextAsync("השמעה");

        // וידוא שהנגן מוסתר תחילה
        var playerDock = Page.Locator("#req-audio-player-bar");
        await Assertions.Expect(playerDock).Not.ToBeVisibleAsync();

        // לחיצה על כפתור השמעה
        await playBtn.ClickAsync();

        // אימות שסרגל הנגן נפתח ומציג את פרטי השיעור
        await Assertions.Expect(playerDock).ToBeVisibleAsync();
        var playerTitle = Page.Locator("#req-player-title");
        var playerSubtitle = Page.Locator("#req-player-subtitle");
        await Assertions.Expect(playerTitle).ToHaveTextAsync("תהילים פרק כג");
        await Assertions.Expect(playerSubtitle).ToContainTextAsync("דוד המלך");

        // סגירת הנגן באמצעות כפתור ✕
        var closeBtn = Page.Locator("#btn-player-close");
        await closeBtn.ClickAsync();
        await Assertions.Expect(playerDock).Not.ToBeVisibleAsync();
    }
}

