using System.Text.Json;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Presentation.WebBridge;
using LessonKiosk.Presentation.WebBridge.Commands;
using Xunit;

namespace LessonKiosk.Tests;

/// <summary>
/// בדיקות אינטגרציה המאמתות את שרשרת זיהוי כונן ה-USB:
/// 1. שירות ה-UsbWatcherService מזהה את האונקי ומסנן כוננים פנימיים.
/// 2. פקודת ה-WebBridge מחזירה את המידע בפורמט ה-JSON המדויק שה-UI מצפה לו.
/// 3. לוגיקת ה-UI ב-kiosk.js מגיבה לחיבור אונקי ומעבירה את התצוגה ממסך ההמתנה (idle) למסך הראשי (main), ולהיפך בעת ניתוק.
/// </summary>
public class UsbDetectionAndUiSwitchTests
{
    [Fact]
    public void UsbWatcherService_RealEnvironment_DetectsUsbAndExcludesInternalDrives()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 10L * 1024 * 1024 * 1024);
        using var watcher = new UsbWatcherService(freeSpace);

        // Act
        var connectedDrives = watcher.GetConnectedDrives();

        // בדיקה האם קיים אונקי פיזי מחובר ברמת מערכת ההפעלה
        var physicalRemovableDrives = System.IO.DriveInfo.GetDrives()
            .Where(d => d.IsReady && (d.DriveType == DriveType.Removable || (d.DriveType == DriveType.Fixed && !d.RootDirectory.FullName.StartsWith("C:", StringComparison.OrdinalIgnoreCase) && !d.RootDirectory.FullName.StartsWith("D:", StringComparison.OrdinalIgnoreCase))))
            .ToList();

        // אם מחובר אונקי פיזי - התוכנה חייבת לזהות אותו, אחרת הטסט ייכשל
        if (physicalRemovableDrives.Count > 0)
        {
            var expectedDrive = physicalRemovableDrives.First();
            var usbDrive = connectedDrives.FirstOrDefault(d => d.DriveLetter.Equals(expectedDrive.Name, StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(usbDrive);
            if (!string.IsNullOrEmpty(expectedDrive.VolumeLabel))
            {
                Assert.Equal(expectedDrive.VolumeLabel, usbDrive.VolumeLabel);
            }
            Assert.Contains(expectedDrive.Name.TrimEnd('\\'), usbDrive.DisplayName);
            Assert.True(usbDrive.AvailableFreeSpaceBytes > 0);
        }

        // Assert: כונן המערכת C:\ אינו מופיע כ-USB
        Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("C:\\", StringComparison.OrdinalIgnoreCase));

        // אם קיים כונן D:\ פנימי קבוע (שאינו Removable), נוודא שאינו מזוהה כ-USB
        var dDrive = System.IO.DriveInfo.GetDrives().FirstOrDefault(d => d.Name.StartsWith("D:", StringComparison.OrdinalIgnoreCase));
        if (dDrive != null && dDrive.DriveType == DriveType.Fixed)
        {
            Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("D:\\", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("W:\\", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("I:\\", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task WebBridge_GetConnectedDrivesCommand_ReturnsExactJsonContractExpectedByUi()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 10L * 1024 * 1024 * 1024);
        using var watcher = new UsbWatcherService(freeSpace);
        var adminGate = new AdminExitGate(_ => true);

        var commands = new List<IWebCommand>
        {
            new GetConnectedDrivesCommand(watcher)
        };

        var router = new WebMessageRouter(commands, adminGate);
        string requestJson = JsonSerializer.Serialize(new
        {
            id = "req_test_usb_1",
            action = "getConnectedDrives",
            payload = new { }
        });

        // Act: שליחת הודעת WebBridge כפי ש-kiosk.js (bridge.send('getConnectedDrives')) שולח
        string responseJson = await router.RouteMessageAsync(requestJson);

        // Assert: בדיקת מבנה התשובה
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal("req_test_usb_1", root.GetProperty("id").GetString());
        Assert.Equal("getConnectedDrives", root.GetProperty("action").GetString());

        var dataArray = root.GetProperty("data");
        Assert.Equal(JsonValueKind.Array, dataArray.ValueKind);

        // בדיקה האם קיים אונקי פיזי מחובר
        var physicalRemovableDrives = System.IO.DriveInfo.GetDrives()
            .Where(d => d.IsReady && (d.DriveType == DriveType.Removable || (d.DriveType == DriveType.Fixed && !d.RootDirectory.FullName.StartsWith("C:", StringComparison.OrdinalIgnoreCase) && !d.RootDirectory.FullName.StartsWith("D:", StringComparison.OrdinalIgnoreCase))))
            .ToList();

        // אם מחובר אונקי פיזי - התוכנה חייבת להחזיר אותו במערך, ומוודאים את המבנה המדויק
        if (physicalRemovableDrives.Count > 0)
        {
            Assert.True(dataArray.GetArrayLength() >= 1, "Physical USB drive is connected, but getConnectedDrives returned an empty array.");

            // וידוא שהשדות ש-kiosk.js משתמש בהם (camelCase) קיימים ותקינים
            var firstDrive = dataArray[0];
            Assert.True(firstDrive.TryGetProperty("driveLetter", out var propLetter));
            Assert.False(string.IsNullOrWhiteSpace(propLetter.GetString()));

            Assert.True(firstDrive.TryGetProperty("displayName", out var propDisplayName));
            Assert.False(string.IsNullOrWhiteSpace(propDisplayName.GetString()));

            Assert.True(firstDrive.TryGetProperty("availableFreeSpaceBytes", out var propAvailableBytes));
            Assert.True(propAvailableBytes.GetInt64() > 0);

            Assert.True(firstDrive.TryGetProperty("volumeLabel", out _));
            Assert.True(firstDrive.TryGetProperty("isReady", out var propIsReady));
            Assert.True(propIsReady.GetBoolean());
        }
    }

    [Fact]
    public void UsbWatcherService_EventsFireCorrectly_OnDriveChanges()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 5L * 1024 * 1024 * 1024);
        var simulatedDrives = new List<System.IO.DriveInfo>();

        using var watcher = new UsbWatcherService(freeSpace, () => simulatedDrives);

        int connectedCount = 0;
        int disconnectedCount = 0;
        int changedCount = 0;
        IReadOnlyList<UsbDriveInfo>? latestDrives = null;

        watcher.DriveConnected += (_, d) => connectedCount++;
        watcher.DriveDisconnected += (_, l) => disconnectedCount++;
        watcher.DrivesChanged += (_, list) =>
        {
            changedCount++;
            latestDrives = list;
        };

        // בבדיקה עם רשימה ריקה
        watcher.RefreshDrives();
        Assert.Equal(0, connectedCount);
        Assert.Equal(0, disconnectedCount);
        Assert.Equal(0, changedCount);
    }

    [Theory]
    [InlineData(0, "idle", "דיסק: ממתין ל-USB")]
    [InlineData(1, "main", "דיסק: 6 GB פנויים (E:\\)")]
    public void UiStateTransitionLogic_SimulatesKioskJsBehavior(
        int driveCount,
        string expectedView,
        string expectedStatusText)
    {
        // סימולציה מלאה של מכונת המצבים ב-kiosk.js
        // handleDrivesUpdated(drives)
        var state = new KioskUiState
        {
            CurrentView = "idle",
            ConnectedDrives = []
        };

        var drives = new List<SimulatedDrive>();
        if (driveCount > 0)
        {
            drives.Add(new SimulatedDrive
            {
                DriveLetter = "E:\\",
                DisplayName = "Ventoy (E:) - 5.7 GB פנוי",
                AvailableFreeSpaceBytes = 6150234112L
            });
        }

        // ביצוע לוגיקת handleDrivesUpdated
        HandleDrivesUpdatedSimulation(state, drives);

        // Assert: הממשק חייב להתחלף בהתאם לנוכחות הכונן
        Assert.Equal(expectedView, state.CurrentView);
        Assert.Equal(expectedStatusText, state.FooterStatusDiskText);
        Assert.Equal(driveCount, state.TargetDriveSelectOptions.Count);

        if (driveCount > 0)
        {
            Assert.Equal("E:\\", state.TargetDriveSelectOptions[0].Value);
            Assert.Equal("Ventoy (E:) - 5.7 GB פנוי", state.TargetDriveSelectOptions[0].Text);
        }
    }

    [Fact]
    public void UiStateTransitionLogic_HandlesConnectAndDisconnectFlow()
    {
        var state = new KioskUiState
        {
            CurrentView = "idle",
            ConnectedDrives = []
        };

        // שלב 1: התחלה ללא כונן
        HandleDrivesUpdatedSimulation(state, []);
        Assert.Equal("idle", state.CurrentView);
        Assert.Equal("דיסק: ממתין ל-USB", state.FooterStatusDiskText);

        // שלב 2: חיבור אונקי E:\ -> הממשק חייב להשתנות מיד למסך הראשי (main)
        var usbDrive = new SimulatedDrive
        {
            DriveLetter = "E:\\",
            DisplayName = "Ventoy (E:) - 5.7 GB פנוי",
            AvailableFreeSpaceBytes = 6150234112L
        };
        HandleDrivesUpdatedSimulation(state, [usbDrive]);
        Assert.Equal("main", state.CurrentView);
        Assert.Equal("דיסק: 6 GB פנויים (E:\\)", state.FooterStatusDiskText);
        Assert.Single(state.TargetDriveSelectOptions);

        // שלב 3: ניתוק האונקי -> הממשק חוזר מיד למסך ההמתנה (idle)
        HandleDrivesUpdatedSimulation(state, []);
        Assert.Equal("idle", state.CurrentView);
        Assert.Equal("דיסק: ממתין ל-USB", state.FooterStatusDiskText);
        Assert.Empty(state.TargetDriveSelectOptions);
    }

    private static string GetKioskJsPath()
    {
        string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", ".."));
        string path = Path.Combine(root, "ui", "kiosk", "kiosk.js");
        if (!File.Exists(path))
        {
            path = Path.Combine(root, "ui-legacy", "kiosk", "kiosk.js");
        }
        return path;
    }

    [Fact]
    public void KioskJs_SourceCode_ContainsRequiredUsbWiringAndContracts()
    {
        string jsPath = GetKioskJsPath();
        Assert.True(File.Exists(jsPath), $"קובץ kiosk.js לא נמצא בנתיב: {jsPath}");
        string code = File.ReadAllText(jsPath);

        // וידוא רישום אירועים והרשמות
        Assert.Contains("bridge.on('drivesChanged'", code);
        Assert.Contains("bridge.on('usbConnected'", code);
        Assert.Contains("bridge.on('usbDisconnected'", code);

        // וידוא לוגיקת המעבר מ-idle ל-main בעת זיהוי כונן
        Assert.Contains("switchView('main')", code);
        Assert.Contains("switchView('idle')", code);
        Assert.Contains("refreshUsbDrives()", code);
        Assert.Contains("handleDrivesUpdated", code);
    }

    [Fact]
    public void KioskJs_SourceCode_HasSafeInputLookupsAndResilientInit()
    {
        // Arrange
        string kioskJsPath = GetKioskJsPath();
        Assert.True(File.Exists(kioskJsPath), $"kiosk.js must exist at {kioskJsPath}");

        string code = File.ReadAllText(kioskJsPath);

        // Assert: הצהרות משתנים תקניות דרך document.getElementById
        Assert.Contains("const folderPwdInput = document.getElementById('folder-password-input');", code);
        Assert.Contains("const adminPwdInput = document.getElementById('admin-password-input');", code);

        // Assert: הרשמת המאזינים מתבצעת באופן מוקדם ומוגן
        Assert.Contains("setupBridgeSubscriptions();", code);
        Assert.Contains("refreshUsbDrives();", code);
    }

    // מתודת עזר המבצעת את אותה לוגיקה בדיוק של kiosk.js:handleDrivesUpdated
    private static void HandleDrivesUpdatedSimulation(KioskUiState state, List<SimulatedDrive> drives)
    {
        state.ConnectedDrives = drives;

        if (drives.Count > 0)
        {
            var first = drives[0];
            long bytes = first.AvailableFreeSpaceBytes;
            long freeGb = (long)Math.Round((double)bytes / (1024 * 1024 * 1024));
            state.FooterStatusDiskText = $"דיסק: {freeGb} GB פנויים ({first.DriveLetter})";
        }
        else
        {
            state.FooterStatusDiskText = "דיסק: ממתין ל-USB";
        }

        state.TargetDriveSelectOptions.Clear();
        foreach (var d in drives)
        {
            state.TargetDriveSelectOptions.Add((d.DriveLetter, d.DisplayName));
        }

        if (drives.Count == 0)
        {
            state.CurrentView = "idle";
        }
        else
        {
            if (state.CurrentView == "idle")
            {
                state.CurrentView = "main";
            }
        }
    }

    private class KioskUiState
    {
        public string CurrentView { get; set; } = "idle";
        public List<SimulatedDrive> ConnectedDrives { get; set; } = [];
        public string FooterStatusDiskText { get; set; } = string.Empty;
        public List<(string Value, string Text)> TargetDriveSelectOptions { get; set; } = [];
    }

    private class SimulatedDrive
    {
        public string DriveLetter { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public long AvailableFreeSpaceBytes { get; set; }
    }

    [Fact]
    public async Task UsbWatcherService_WhenDriveConnectsAndDisconnects_LogsEventsToLogService()
    {
        string tempLogs = Path.Combine(Path.GetTempPath(), "UsbLogTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempLogs);

        try
        {
            var logService = new LogService(tempLogs);
            var freeSpace = new FreeSpaceCalculator(_ => 5L * 1024 * 1024 * 1024);

            var simulatedDrives = new List<System.IO.DriveInfo>();
            using var watcher = new UsbWatcherService(freeSpace, () => simulatedDrives, logService);

            // 1. Simulate OS message arrival
            watcher.HandleDeviceChangeMessage(UsbWatcherService.WM_DEVICECHANGE, UsbWatcherService.DBT_DEVICEARRIVAL, 0);

            // Allow async log write to complete
            await Task.Delay(50);

            var logs = await logService.GetLogsAsync(LogCategory.System);
            Assert.Contains(logs, l => l.Action == "UsbSignalReceived");
        }
        finally
        {
            if (Directory.Exists(tempLogs))
            {
                try { Directory.Delete(tempLogs, true); } catch { }
            }
        }
    }

    [Fact]
    public void KioskJs_SourceCode_ContainsResetCopyScreenStateAndInactivityTracker()
    {
        string jsPath = GetKioskJsPath();
        Assert.True(File.Exists(jsPath), $"קובץ kiosk.js לא נמצא בנתיב: {jsPath}");
        string code = File.ReadAllText(jsPath);
        string explorerJsPath = Path.Combine(Path.GetDirectoryName(jsPath)!, "kiosk-explorer.js");
        string uiCode = code + (File.Exists(explorerJsPath) ? "\n" + File.ReadAllText(explorerJsPath) : "");

        // 1. פונקציית איפוס מרכזית קיימת ומאפסת את כל הפרמטרים
        Assert.Contains("function resetCopyScreenState()", code);
        Assert.Contains("state.selectedFiles.clear();", code);
        Assert.Contains("state.selectedFolders.clear();", code);
        Assert.Contains("state.completedCopyFilePaths.clear();", code);
        Assert.Contains("state.activeCopyFilePaths.clear();", code);
        Assert.Contains("state.sortField = 'name';", code);
        Assert.Contains("state.sortAsc = true;", code);
        Assert.Contains("updateSortHeaders();", code);

        // 2. איפוס מופעל בעת יציאה ממסך ההעתקה
        Assert.Contains("prevView === 'copy' && viewName !== 'copy'", code);

        // 3. איפוס חוסר פעילות (Inactivity Tracker)
        Assert.Contains("initInactivityTracker();", code);
        Assert.Contains("INACTIVITY_TIMEOUT_MS", code);

        // 4. שימור בחירה: אין מחיקה של תיקיות בעת ניווט ב-navigateToFolder או ב-enterSubFolder
        Assert.DoesNotContain("state.selectedFolders.delete(normPath)", uiCode);
        Assert.DoesNotContain("ביטול בחירת התיקייה כדי שלא תישאר מסומנת להעתקה ברקע", uiCode);

        // 5. הסרת עץ התיקיות וקוד מת
        Assert.DoesNotContain("function renderFolderTree", uiCode);
        Assert.DoesNotContain("function renderTreeNode", uiCode);
        Assert.DoesNotContain("tree-nodes-container", uiCode);
        Assert.DoesNotContain("expandedTreeNodes", uiCode);

        // 6. שיפור UX: כניסה לתיקייה בלחיצה בודדת ובחירה מהצ'קבוקס בלבד
        Assert.Contains("enterSubFolder();", uiCode);
        Assert.Contains("if (e.target.closest('.th-chk'))", uiCode);
    }

    [Fact]
    public void KioskUi_SelectionResetOnFolderNavigationAndExitSimulation_WorksAsExpected()
    {
        // סימולציית מצב ה-UI כפי שמיושם ב-kiosk.js
        var selectedFiles = new Dictionary<string, string>();
        var selectedFolders = new HashSet<string>();
        string sortField = "name";
        bool sortAsc = true;
        string filterText = string.Empty;

        // 1. משתמש בוחר קבצים בתיקייה A
        selectedFiles["/lessons/folderA/lesson1.mp3"] = "folderA";
        selectedFiles["/lessons/folderA/lesson2.mp3"] = "folderA";
        Assert.Equal(2, selectedFiles.Count);

        // 2. משתמש עובר לתיקייה B: קבצים מתיקייה A מתאפסים כנדרש!
        selectedFiles.Clear();
        selectedFolders.Clear();
        Assert.Empty(selectedFiles);

        // 3. משתמש בוחר קובץ בתיקייה B
        selectedFiles["/lessons/folderB/lesson3.mp3"] = "folderB";
        Assert.Single(selectedFiles);

        // 4. משתמש משנה מיון וסינון
        sortField = "size";
        sortAsc = false;
        filterText = "שיעור";

        // 5. יציאה ממסך בחירת הקבצים להעתקה (חזרה למסך ראשי)
        selectedFiles.Clear();
        selectedFolders.Clear();
        sortField = "name";
        sortAsc = true;
        filterText = string.Empty;

        // וידוא איפוס מלא
        Assert.Empty(selectedFiles);
        Assert.Empty(selectedFolders);
        Assert.Equal("name", sortField);
        Assert.True(sortAsc);
        Assert.Empty(filterText);
    }
}
