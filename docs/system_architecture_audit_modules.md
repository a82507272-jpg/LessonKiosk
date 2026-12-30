# ארכיטקטורת מערכת "שמעתא" ומפת חלוקה לביקורת (System Architecture & Audit Modules)

מסמך זה מרכז את מבנה המערכת הכולל ואת חלוקתה ל-6 מודולים עצמאיים ומובחנים לצורך ביצוע ביקורת קוד ממוקדת ומעמיקה (**Ponytail Audit**). 

---

## 🏛️ 1. דיאגרמת ארכיטקטורת שכבות וזרימת מידע (System Architecture Flow)

התרשים להלן מתאר את זרימת הפקודות והנתונים בין שכבות המערכת השונות: ממשק המשתמש בדפדפן, ערוץ הגישור (WebBridge), מעטפת ה-Host, שירותי הליבה ב-C#, ותהליך הפיקוח החיצוני (Watchdog).

```mermaid
flowchart TD
    %% Styling Definitions
    classDef uiStyle fill:#1E293B,stroke:#38BDF8,stroke-width:2px,color:#F8FAFC;
    classDef bridgeStyle fill:#312E81,stroke:#818CF8,stroke-width:2px,color:#F8FAFC;
    classDef coreStyle fill:#064E3B,stroke:#34D399,stroke-width:2px,color:#F8FAFC;
    classDef osStyle fill:#78350F,stroke:#FBBF24,stroke-width:2px,color:#F8FAFC;
    classDef hostStyle fill:#831843,stroke:#F472B6,stroke-width:2px,color:#F8FAFC;
    classDef watchdogStyle fill:#4C1D95,stroke:#C084FC,stroke-width:2px,color:#F8FAFC;
    classDef hwStyle fill:#0F172A,stroke:#94A3B8,stroke-width:2px,color:#F8FAFC;

    subgraph Batch1 ["📦 חלק 1: ממשק משתמש (React 19 + Vite UI)"]
        direction TB
        KioskUI["🖥️ עמדת תלמיד (KioskApp & Views)"]:::uiStyle
        AdminUI["⚙️ ממשק ניהול (AdminApp & Panes)"]:::uiStyle
        UIStores["🧠 ניהול State (useKioskStore / useAdminStore)"]:::uiStyle
        UITouch["⌨️ מקלדת וירטואלית וטיימר אי-פעילות"]:::uiStyle
        KioskUI --> UIStores
        AdminUI --> UIStores
    end

    subgraph Batch2 ["🌉 חלק 2: שכבת הגישור והפרוטוקול (WebBridge & IPC)"]
        direction TB
        TSClient["TypeScript WebBridgeClient"]:::bridgeStyle
        Router["C# WebMessageRouter"]:::bridgeStyle
        CmdHandlers["37+ פקודות ו-11+ אירועי Push"]:::bridgeStyle
        TSClient <-->|"JSON IPC (postMessage / WebMessage)"| Router
        Router --> CmdHandlers
    end

    subgraph Batch5 ["🛡️ חלק 5: מעטפת המערכת ואכיפת קיוסק (Shell & Enforcement)"]
        direction TB
        AppBoot["AppBootstrapper & WPF Host"]:::hostStyle
        WebView["WebView2 Control (Virtual Host https://ui.kiosk)"]:::hostStyle
        Enforce["InputGuard & Win32 Hooks (חסימת Alt-Tab / WinKeys)"]:::hostStyle
        AppBoot --> WebView
        AppBoot --> Enforce
    end

    subgraph Batch3 ["⚙️ חלק 3: מנוע ההעתקה וסייר התיקיות (Core File Engine)"]
        direction TB
        CopyEng["FileCopyService (.partial & Recovery)"]:::coreStyle
        TreeSvc["FolderTreeService (Zero-Recursion)"]:::coreStyle
        LockReg["DestinationLockRegistry (בקרת נעילת יעדים)"]:::coreStyle
        DupDetect["DuplicateDetectionService"]:::coreStyle
        CopyEng --> LockReg
        CopyEng --> DupDetect
    end

    subgraph Batch4 ["🔌 חלק 4: שירותי חומרה, קונפיגורציה ואבטחה (OS Services & Security)"]
        direction TB
        UsbWatcher["UsbWatcherService (זיהוי WMI ו-Debounce)"]:::osStyle
        PassSvc["Admin & Folder Password Services (PBKDF2)"]:::osStyle
        LicSvc["LicenseService & MachineId (הגנת Trial)"]:::osStyle
        ReqQueue["RequestQueueService & DocxReader"]:::osStyle
    end

    subgraph Batch6 ["👁️ חלק 6: תהליך פיקוח חיצוני והפצה (Watchdog & Lean)"]
        direction TB
        Supervisor["ProcessSupervisor (ניטור תהליך האפליקציה)"]:::watchdogStyle
        Heartbeat["HeartbeatMonitor & CrashCircuitBreaker"]:::watchdogStyle
        DeployPack["סקריפטי הפצה (build-release.ps1) וניקוי קוד מת"]:::watchdogStyle
        Supervisor --> Heartbeat
    end

    subgraph Hardware ["💻 חומרה, התקנים ומערכת הפעלה"]
        direction LR
        USBDisk["💾 כונן USB חיצוני"]:::hwStyle
        MainStorage["🗄️ מאגר שיעורים מקומי / רשת"]:::hwStyle
        WindowsOS["🪟 Windows OS (Registry, Taskbar, Policies)"]:::hwStyle
    end

    %% Inter-subgraph relationships
    UIStores <-->|"קריאות RPC ואירועים"| TSClient
    WebView --- TSClient
    CmdHandlers -->|"הוראות ניווט והעתקה"| Batch3
    CmdHandlers -->|"הגדרות וזיהוי כוננים"| Batch4
    Enforce --- WindowsOS
    Batch3 <-->|"קריאה מהמאגר וכתיבה ל-USB"| MainStorage
    Batch3 <-->|"העתקה בטוחה ואימות נפח"| USBDisk
    UsbWatcher <-->|"זיהוי חיבור וניתוק דיסק"| USBDisk
    Supervisor <-->|"Heartbeat IPC & הפעלה מחדש"| AppBoot
```

---

## 🧩 2. מפת החלוקה המודולרית לביקורת (6-Module Audit Breakdown)

כל מודול מתוכנן לפעול כיחידה אוטונומית בביקורת Ponytail, עם תחום אחריות ברור, בדיקות ייעודיות ומוקדי סיכון ספציפיים.

```mermaid
graph TD
    classDef b1 fill:#0F172A,stroke:#38BDF8,stroke-width:2px,color:#F8FAFC;
    classDef b2 fill:#0F172A,stroke:#818CF8,stroke-width:2px,color:#F8FAFC;
    classDef b3 fill:#0F172A,stroke:#34D399,stroke-width:2px,color:#F8FAFC;
    classDef b4 fill:#0F172A,stroke:#FBBF24,stroke-width:2px,color:#F8FAFC;
    classDef b5 fill:#0F172A,stroke:#F472B6,stroke-width:2px,color:#F8FAFC;
    classDef b6 fill:#0F172A,stroke:#C084FC,stroke-width:2px,color:#F8FAFC;

    B1["📦 חלק 1: ממשק משתמש (React UI)
    • עמדת תלמיד וממשק ניהול
    • חנות Zustand ומצב גלובלי
    • טיימר חוסר פעילות ומקלדת"]:::b1

    B2["🌉 חלק 2: תקשורת ופרוטוקול (WebBridge)
    • חוזה טיפוסים C# ↔ TS
    • ניתוב 37 פקודות ו-11 אירועים
    • טיפול בשגיאות JSON ו-Mock"]:::b2

    B3["⚙️ חלק 3: מנוע ההעתקה וסייר (Core File Engine)
    • העתקה חסינה (.partial ו-Recovery)
    • סייר Zero-Recursion מהיר
    • נעילת יעדים וחישוב מהירות"]:::b3

    B4["🔌 חלק 4: שירותי סביבה וחומרה (OS Services)
    • זיהוי USB עמיד (Debounce / WMI)
    • אבטחת סיסמאות וקובץ Trial
    • תור בקשות וקריאת קובצי Word"]:::b4

    B5["🛡️ חלק 5: מעטפת ואכיפת סביבה (Host & Kiosk)
    • נעילת Win32 Hooks (InputGuard)
    • הגדרות ומטמון של WebView2
    • יציאת חירום ומעבר מנהל"]:::b5

    B6["👁️ חלק 6: פיקוח ואמינות (Watchdog & Lean)
    • השגחה חיצונית על קריסות (CircuitBreaker)
    • שחרור Handles ו-Heartbeat
    • ניקוי קוד מת וסקריפט הבנייה"]:::b6

    B1 <-->|"IPC Contract"| B2
    B2 -->|"Execution"| B3
    B2 -->|"Hardware Events"| B4
    B5 -->|"Hosts"| B1
    B5 -->|"Enforces"| B2
    B6 -.->|"Monitors"| B5
```

---

## 📋 3. פירוט מודולי הביקורת (Audit Scope & Responsibilities)

### 🔹 חלק 1: ממשק המשתמש (React Frontend - Kiosk & Admin UI)
- **קבצים ונתיבים מרכזיים:**
  - עמדת תלמיד: [`ui/src/kiosk/KioskApp.tsx`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/kiosk/KioskApp.tsx), [`ui/src/kiosk/views/`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/kiosk/views/) (`IdleView.tsx`, `MainActionView.tsx`, `CopyView.tsx`, `RequestView.tsx`)
  - ניהול State: [`ui/src/kiosk/store/useKioskStore.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/kiosk/store/useKioskStore.ts)
  - ממשק ניהול: [`ui/src/admin/AdminApp.tsx`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/admin/AdminApp.tsx), [`ui/src/admin/store/useAdminStore.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/admin/store/useAdminStore.ts), [`ui/src/admin/panes/`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/admin/panes/)
  - רכיבים משותפים: [`ui/src/components/FileExplorer/`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/components/FileExplorer/), [`ui/src/components/VirtualKeyboard/`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/components/VirtualKeyboard/), מודאלים.
- **בדיקות מלוות:** בדיקות Vitest ב-[`ui/src/**/*.test.ts*`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/).
- **מוקד ביקורת Ponytail:**
  1. *State Hygiene:* איפוס מלא של מצב העמדה והרשאות מנהל בסיום סשן או בתפוגת טיימר אי-פעילות (100 שניות + 20 שניות אזהרה).
  2. *ביצועי מגע ורינדור:* מניעת Render Loops ושימוש יעיל ב-Virtual Scrolling בטבלאות גדולות.
  3. *קלט עברי ומקלדת וירטואלית:* תקינות הקלדה, החרגת מחווני ווליום (`input[type=range]`), ומיון עברי אחיד (`localeCompare('he')`).
  4. *רזון קוד (Lean):* איתור קומפוננטות כפולות, קבצים יתומים וסגנונות CSS עודפים.

---

### 🔹 חלק 2: שכבת הגישור והפרוטוקול (WebBridge & IPC Contract)
- **קבצים ונתיבים מרכזיים:**
  - צד לקוח (TS): [`ui/src/bridge/WebBridgeClient.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/bridge/WebBridgeClient.ts), [`ui/src/bridge/bridgeTypes.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/bridge/bridgeTypes.ts), [`ui/src/bridge/browserMock.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/bridge/browserMock.ts)
  - צד שרת (C#): [`src/LessonKiosk.Presentation/WebBridge/WebMessageRouter.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebBridge/WebMessageRouter.cs), [`IWebCommand.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebBridge/IWebCommand.cs), פקודות ב-[`src/LessonKiosk.Presentation/WebBridge/Commands/`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebBridge/Commands/)
- **בדיקות מלוות:** [`src/LessonKiosk.Tests/WebBridgeTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/WebBridgeTests.cs), [`ui/src/bridge/__tests__/WebBridgeClient.test.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/bridge/__tests__/WebBridgeClient.test.ts).
- **מוקד ביקורת Ponytail:**
  1. *תאימות חוזה (Contract Integrity):* התאמה חד-ערכית בין 37 הפקודות ו-11 האירועים ב-TypeScript למחלקות ה-C#.
  2. *עמידות בפני שגיאות פענוח:* הגנה מפני קריסות `SyntaxError` על הודעות שאינן בפורמט JSON תקין.
  3. *בדיקת קלט וגבולות נתיבים (Path Traversal):* וידוא שפרמטרי נתיבים המגיעים מה-UI עוברים בדיקת גבולות קשיחה לפני גישה לדיסק.
  4. *דליפות זיכרון באירועים:* שחרור מלא של Event Listeners בעת ניווט ואיפוס.

---

### 🔹 חלק 3: מנוע ההעתקה וסייר התיקיות (Core File Engine & Storage Management)
- **קבצים ונתיבים מרכזיים:**
  - מנוע העתקה: [`src/LessonKiosk.Core/Services/FileCopyService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/FileCopyService.cs), [`CopyRecoveryService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/CopyRecoveryService.cs), [`RollingSpeedTracker.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/RollingSpeedTracker.cs)
  - נעילת נתיבים ומניעת כפילויות: [`DestinationLockRegistry.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/DestinationLockRegistry.cs), [`DuplicateDetectionService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/DuplicateDetectionService.cs)
  - סייר ונפח: [`FolderTreeService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/FolderTreeService.cs), [`FreeSpaceCalculator.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/FreeSpaceCalculator.cs), [`LessonsPathProvider.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/LessonsPathProvider.cs)
- **בדיקות מלוות:** [`FileCopyAndConcurrencyTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/FileCopyAndConcurrencyTests.cs), [`FolderBoundaryTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/FolderBoundaryTests.cs), [`FolderServicesTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/FolderServicesTests.cs), [`LessonsPathAndBoundaryTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/LessonsPathAndBoundaryTests.cs).
- **מוקד ביקורת Ponytail:**
  1. *מקביליות ונעילת משאבים:* עבודה תקינה של `DestinationLockRegistry` למניעת התנגשויות בהעתקה למספר יעדים בו-זמנית.
  2. *מדיניות Zero-Recursion:* וידוא מוחלט שאין סריקת תתי-תיקיות רקורסיבית העלולה לתקוע את המערכת על מאגרי ענק.
  3. *ניהול זיכרון של עבודות שהסתיימו:* וידוא שמדיניות ניקוי עבודות ישנות (`TrimCompletedJobs`) מונעת דליפות זיכרון בסשנים ארוכים.
  4. *חסינות בפני ניתוק USB:* ניקוי וטיפול בקובצי `.partial` ועדכון מהירות מדויק ב-`RollingSpeedTracker`.

---

### 🔹 חלק 4: שירותי סביבה, חומרה, קונפיגורציה ואבטחה לוגית (OS Services & Security)
- **קבצים ונתיבים מרכזיים:**
  - זיהוי חומרה וכוננים: [`src/LessonKiosk.Core/Services/UsbWatcherService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/UsbWatcherService.cs)
  - אבטחה וסיסמאות: [`AdminPasswordService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/AdminPasswordService.cs), [`FolderPasswordService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/FolderPasswordService.cs)
  - רישוי והגנה: [`LicenseService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/LicenseService.cs), [`MachineIdService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/MachineIdService.cs)
  - תור בקשות ולוגים: [`RequestQueueService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/RequestQueueService.cs), [`DocxAnnouncementReader.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/DocxAnnouncementReader.cs), [`LogService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/LogService.cs)
- **בדיקות מלוות:** [`ConfigAndUsbTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/ConfigAndUsbTests.cs), [`AdminPasswordTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/AdminPasswordTests.cs), [`DocxAnnouncementReaderTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/DocxAnnouncementReaderTests.cs), [`RequestQueueAndLogTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/RequestQueueAndLogTests.cs).
- **מוקד ביקורת Ponytail:**
  1. *עמידות זיהוי USB:* הגנה מריצה חוזרת (Re-entrancy) ואירועי WMI מהירים באמצעות `Interlocked.CompareExchange`.
  2. *אבטחת גיבוב ומניעת זיוף:* אימות HMAC על קובץ ה-Trial, מניעת מניפולציות של שעון המערכת, וחוזק מנגנון ה-PBKDF2.
  3. *נעילת קבצים (File Locks):* סגירה בטוחה של זרמי קבצים (Streams) בעת קריאת מודעות Word מקומיות וכתיבת רשומות יומן.

---

### 🔹 חלק 5: מעטפת המערכת ואכיפת סביבת קיוסק (Host Shell & Enforcement)
- **קבצים ונתיבים מרכזיים:**
  - אתחול ומעטפת: [`src/LessonKiosk.App/AppBootstrapper.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.App/AppBootstrapper.cs), [`App.xaml.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.App/App.xaml.cs), [`HeartbeatService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.App/Services/HeartbeatService.cs)
  - חלון ראשי ו-WebView2: [`src/LessonKiosk.Presentation/MainWindow.xaml.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/MainWindow.xaml.cs), [`WebViewHost.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebViewHost.cs), [`EmergencyExitDialog.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/EmergencyExitDialog.cs)
  - אכיפה וחסימות Win32: [`src/LessonKiosk.Enforcement/InputGuard.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Enforcement/InputGuard.cs), [`SystemPolicyGuard.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Enforcement/SystemPolicyGuard.cs), [`TaskbarController.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Enforcement/TaskbarController.cs), [`AdminExitGate.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Enforcement/AdminExitGate.cs)
- **בדיקות מלוות:** [`EnforcementTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/EnforcementTests.cs), [`HardeningResilienceTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/HardeningResilienceTests.cs), [`DevModeBootstrapperTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/DevModeBootstrapperTests.cs).
- **מוקד ביקורת Ponytail:**
  1. *חסימת בריחה מהקיוסק (Kiosk Escape):* וידוא שכל צירופי המקשים המסוכנים נלכדים ב-3 השכבות (Win32 Low-Level Hook, WPF KeyDown, ו-React keydown).
  2. *הגדרות WebView2 ואבטחת נכסים:* נטרול מטמון דיסק (`--disable-http-cache`), הרשאות דפדפן חסומות, ומיפוי נקי של Virtual Host Scheme (`https://ui.kiosk/`).
  3. *שחרור משאבים ביציאה:* פירוק מסודר של Win32 Hooks ואירועי חלון בסיום האפליקציה או במעבר חירום.

---

### 🔹 חלק 6: תהליך פיקוח חיצוני, בנייה וניקיון קוד מת (Watchdog, Deploy & Lean)
- **קבצים ונתיבים מרכזיים:**
  - תהליך פיקוח: [`src/LessonKiosk.Watchdog/Program.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Watchdog/Program.cs), [`ProcessSupervisor.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Watchdog/ProcessSupervisor.cs), [`HeartbeatMonitor.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Watchdog/HeartbeatMonitor.cs), [`CrashCircuitBreaker.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Watchdog/CrashCircuitBreaker.cs)
  - סקריפטי הפצה: [`deploy/build-release.ps1`](file:///c:/Users/temporary/Desktop/shma'ata/deploy/build-release.ps1), [`bump-version.ps1`](file:///c:/Users/temporary/Desktop/shma'ata/bump-version.ps1)
  - קוד יתום / מועמד למחיקה: פרויקט [`src/LessonKiosk.NoiseReduction`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.NoiseReduction), קובץ [`src/LessonKiosk.Presentation/Class1.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/Class1.cs)
- **בדיקות מלוות:** [`WatchdogSupervisorTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/WatchdogSupervisorTests.cs).
- **מוקד ביקורת Ponytail:**
  1. *מניעת לולאת קריסות (Crash Loop Protection):* תפקוד ה-Circuit Breaker במקרה של קריסות חוזרות ונשנות.
  2. *ניהול Process Handles וטיימרים:* סגירה וסילוק מסודר של אובייקטי `Process` ו-`Timer` למניעת דליפות במערכת ההפעלה.
  3. *רזון קוד ומחיקת קוד מת (Lean Cleanup):* הסרת פרויקטים שננטשו ואינם בשימוש, ווידוא שסקריפט ההפצה אינו מצרף קבצים מיותרים לתוצר ההפצה.
