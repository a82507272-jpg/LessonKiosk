# שמעתא — עמדת קיוסק חכמה ומאובטחת להעתקת שיעורי תורה

[![.NET 8](https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat&logo=dotnet)](https://dotnet.microsoft.com/)
[![React 19](https://img.shields.io/badge/UI-React%2019%20%2F%20Vite%20SWC-61DAFB?style=flat&logo=react)](https://react.dev/)
[![Tailwind & shadcn/ui](https://img.shields.io/badge/Design-Tailwind%20%26%20shadcn%2Fui-38BDF8?style=flat&logo=tailwindcss)](https://ui.shadcn.com/)
[![WebView2](https://img.shields.io/badge/Host-WebView2%20Chromium-0078D7?style=flat&logo=microsoftedge)](https://developer.microsoft.com/en-us/microsoft-edge/webview2/)
[![Tests](https://img.shields.io/badge/Tests-37%20Passed-success?style=flat&logo=githubactions)](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6?style=flat&logo=windows)](https://www.microsoft.com/windows)
[![NetFree Ready](https://img.shields.io/badge/Environment-Offline%20%2F%20NetFree%20Ready-2E7D32?style=flat)](#סביבת-הפעלה-אופליין-ונטפרי)

מערכת עמדת קיוסק ייעודית, עצמאית ונעולה הרמטית, שפותחה במיוחד עבור ישיבות, כוללים, בתי מדרש ומוסדות תורה. המערכת מאפשרת לתלמידים ואברכים להעתיק שיעורי תורה, קבצי שמע והרצאות ישירות לכונני דיסק-און-קי (USB), בסביבה מבוקרת, מאובטחת, מותאמת מגע, נגישה וקלה לשימוש, ועמידה לחלוטין בפני ניסיונות בריחה למערכת ההפעלה.

---

## 📋 תוכן עניינים

1. [סקירה כללית וייעוד](#-סקירה-כללית-וייעוד)
2. [עקרונות תכנון וכללי-ברזל](#-עקרונות-תכנון-וכללי-ברזל-core-invariants)
3. [תכונות המערכת](#-תכונות-המערכת)
   - [ממשק התלמיד (Kiosk Mode)](#1-ממשק-התלמיד-kiosk-mode)
   - [ממשק הניהול (Admin Dashboard)](#2-ממשק-הניהול-admin-dashboard)
   - [מעטפת האבטחה והנעילה (Enforcement & Lockdown)](#3-מעטפת-האבטחה-והנעילה-enforcement--lockdown)
   - [מנגנון רישוי והגנת קוד (Licensing & Code Protection)](#4-מנגנון-רישוי-והגנת-קוד-licensing--code-protection)
4. [ארכיטקטורת המערכת והסולושן](#-ארכיטקטורת-המערכת-והסולושן)
   - [דיאגרמת ארכיטקטורה](#דיאגרמת-ארכיטקטורה)
   - [פירוט פרויקטי ה-Solution](#פירוט-פרויקטי-ה-solution)
5. [ספריית קומפוננטות ה-UI המשותפות](#-ספריית-קומפוננטות-ה-ui-המשותפות)
6. [מבנה התיקיות בפרויקט](#-מבנה-התיקיות-בפרויקט)
7. [הוראות הרצה, פיתוח ובדיקות](#-הוראות-הרצה-פיתוח-ובדיקות)
8. [פריסה והתקנה בעמדת ייצור (Production)](#-פריסה-והתקנה-בעמדת-ייצור-production)
9. [פתחי מילוט ותפעול תקלות](#-פתחי-מילוט-ותפעול-תקלות)
10. [הגדרות וקונפיגורציה](#-הגדרות-וקונפיגורציה)

---

## 🎯 סקירה כללית וייעוד

בישיבות ובמוסדות תורה רבים מוקלטים מדי יום עשרות שיעורי עיון, בקיאות, הלכה ומוסר. הפצת השיעורים לתלמידים דורשת עמדת מחשב ייעודית. מחשב רגיל המוצב ברשות הרבים חשוף למספר בעיות קריטיות:
- **זליגה ופריצה למערכת ההפעלה:** סקרנות של משתמשים, גלישה, שינוי הגדרות, התקנת תוכנות או מחיקת קבצים.
- **וירוסים ופגיעה בפרטיות:** חשיפת קבצים פרטיים מדיסק-און-קי של תלמיד אחד לתלמידים אחרים.
- **קריסות והשחתת קבצים:** שליפת כונן USB פתאומית באמצע העתקה המשאירה קבצים חלקיים ופגומים.
- **עומס על הצוות:** בקשות להוספת שיעורים וארגון התיקיות גוזלים זמן רב.

**שמעתא** פותרת את כל האתגרים הללו באמצעות שילוב של **מעטפת C#/.NET 8 מוקשחת** הפועלת כ-Shell תחליפי למערכת ההפעלה, יחד עם **ממשק משתמש אלגנטי, עשיר ומותאם מגע** המופעל באמצעות Microsoft Edge WebView2.

---

## 🛡️ עקרונות תכנון וכללי-ברזל (Core Invariants)

המערכת בנויה על גבי חמישה כללי-ברזל בלתי ניתנים לעקיפה:

1. **אכיפה בלעדית בשכבת ה-Core (Backend Invariant):**  
   שום החלטה ביטחונית או עסקית (בדיקת הרשאות, סיסמאות תיקייה, גבולות נתיב, מניעת כפילויות) אינה מופקדת בידי קוד ה-JavaScript. מעטפת ה-C# חושפת אך ורק פקודות מאובטחות ומאומתות (`IWebCommand`). אין במערכת שום פקודה גולמית (raw) המאפשרת גישה ישירה למערכת הקבצים ללא בדיקת הרשאות.

2. **בידוד מוחלט של כונן המשתמש (USB Sandboxing):**  
   כאשר משתמש מחבר דיסק-און-קי, כל פעולות ההעתקה והארגון מוגבלות אך ורק לתיקיית יעד מוגדרת מראש: `{DriveRoot}\שיעורים שהועתקו\`. המשתמש אינו יכול לגשת, לראות, לשנות או למחוק שום קובץ או תיקייה אחרים הקיימים בכונן שלו.

3. **העתקה אטומית ועמידה לניתוקים (Atomic File Operations):**  
   קבצים מועתקים תמיד עם סיומת זמנית `.partial`. רק לאחר סיום מוצלח של כתיבת הקובץ ואימות גודלו, שמו משונה לסיומת המקורית. אם כונן ה-USB נשלף באמצע ההעתקה, מנגנון ה-Recovery של המערכת מנקה באופן אוטומטי שרידי קבצים חלקיים עם חיבורו מחדש של הכונן ובעליית המערכת.

4. **מניעת מילוי-יתר ומרוצי משימות (Ledger-based Free Space Protection):**  
   בטרם תחילת ההעתקה מתבצע חישוב מדויק של הנפח הנדרש. שירות `FreeSpaceCalculator` מנהל "ספר חשבונות" פנימי שבו נרשם הנפח השמור לכל משימת העתקה פעילה, ובכך מונע מצב של תחרות (Race Condition) שבו מספר משימות ממלאות יחד את הכונן מעבר לקיבולתו.

5. **אבטחה קריפטוגרפית מחמירה:**  
   סיסמאות מנהל וסיסמאות תיקיות מוגנות אינן נשמרות לעולם כטקסט גלוי. הן מגובבות בתקן **PBKDF2-HMAC-SHA256** עם 100,000 איטרציות, Salt ייחודי של 16 בתים והשוואה בזמן קבוע (Constant-Time Comparison) למניעת התקפות תזמון (Timing Attacks).

---

## ✨ תכונות המערכת

### 1. ממשק התלמיד (Kiosk Mode)
- **זיהוי התקני USB אוטומטי (Plug & Play):** האזנה ברמת החומרה להודעות `WM_DEVICECHANGE` של Windows. הכנסת דיסק-און-קי מעבירה מיידית את העמדה ממסך ההמתנה למסך בחירת השיעורים; שליפת הכונן מחזירה מיד למסך הפתיחה ומנקה את נתוני ה-Session.
- **סייר שיעורים עשיר ואינטואיטיבי:**
  - עץ תיקיות רב-שכבתי (רבנים, מסכתות, סדרים, שנים).
  - חיפוש מהיר בזמן אמת בתוכן התיקיות.
  - סינון מובנה לפי סיומות שמע נתמכות (`.mp3`, `.wav`, `.m4a`, `.flac`, `.aac`).
  - ניווט נוח באמצעות שביל ניווט (Breadcrumbs) ורשימת קבצים עם גדלים מדויקים.
- **תמיכה בתיקיות נעולות בסיסמה:** גישה לשיעורים מוגנים (שיעורי צוות, שיעורים פרטיים) דורשת הזנת PIN / סיסמה באמצעות מודאל `PinPadModal` ייעודי מותאם מגע.
- **העתקה רב-קובצית חכמה:**
  - אפשרות לבחירת קבצים בודדים או תיקיות שלמות בלחיצה אחת.
  - סרגל התקדמות חי המציג אחוזי העתקה, מהירות העברה וקצב התקדמות.
  - מניעת כפילויות חכמה: התרעה על קבצים שכבר קיימים ביעד ומניעת העתקה מיותרת.
- **ארגון קבצים ב-USB:** לאחר סיום ההעתקה המשתמש יכול לפתוח סייר קבצים מוגבל (`rootConstraint`) אל תוך תיקיית `שיעורים שהועתקו\`, ליצור בה תת-תיקיות חדשות, לשנות שמות ולמחוק שיעורים ישנים באמצעות מקלדת מסך מובנית.
- **שליחת בקשות להוספת שיעורים:** טופס מובנה שבו תלמיד יכול לבקש מהנהלת המוסד להוסיף שיעור חסר, לבחור את מיקום היעד המבוקש בעץ ולהזין הערות באמצעות מקלדת המסך הוירטואלית.

### 2. ממשק הניהול (Admin Dashboard)
- **כניסה דיסקרטית ומאובטחת:**
  - פתיחה באמצעות קיצור מקשים ייעודי: `Ctrl + Alt + Shift + X`.
  - אימות סיסמת מנהל עם חסימת ניסיונות Brute-Force.
- **סייר ניהול תיקיות וקבצים:**
  - הוספה, שינוי שם ומחיקה של קבצים ותיקיות בתיקיית השיעורים המרכזית (`data/lessons/`).
  - הגנה בסיסמה על תיקיות קיימות והסרת הגנה.
- **ניהול בקשות תלמידים:**
  - צפייה בכל הבקשות שנשלחו מהקיוסק.
  - אישור בקשה וסימונה כבוצעה או דחיית בקשה עם סיבה.
- **יומן אירועים וביקורת (Audit & Security Logs):**
  - תיעוד מלא של פעולות העתקה, תקלות, שגיאות I/O וניסיונות גישה לא מורשים.
  - תיעוד התרעות אבטחה וניסיונות עקיפת ה-Kiosk.
- **הגדרות עמדה ומיתוג:**
  - עדכון שם המוסד / בית המדרש המוצג בכותרת.
  - שינוי טקסט מסך הפתיחה.
  - עדכון סיסמת המנהל הראשית.

### 3. מעטפת האבטחה והנעילה (Enforcement & Lockdown)
- **לכידת מקלדת ברמת ה-Kernel (Low-Level Windows Hooks):**  
  מודול `InputGuard` מתקין `WH_KEYBOARD_LL` ולוכד כל ניסיון לחיצה על מקשי מערכת קריטיים:
  - מקש Windows (ימני ושמאלי)
  - `Alt + Tab`, `Alt + Esc`, `Alt + F4`
  - `Ctrl + Esc`, `Ctrl + Shift + Esc`
  - מקשי הפונקציות: `F1` עד `F12`
  - מקשי תפריטים ו-Context Menu
- **חסימת תפריטי דפדפן:** כיבוי תפריטי קליק ימני ב-WebView2, חסימת הצגת כלי פיתוח (F12 / Inspect Element), ומניעת פתיחת חלונות דפדפן חדשים.
- **חסימת מחוות מגע בקצוות המסך (Edge Gestures):** מניעת החלקת אצבע מקצה המסך לפתיחת Action Center או Task View של Windows.
- **החלפת ה-Shell של Windows:** ריצה כ-Shell ישיר של Windows ללא `explorer.exe` (באמצעות סקריפטי ההגדרה בתיקיית `deploy/`), כך שאין שולחן עבודה, אין שורת משימות ואין תפריט התחל.

### 4. מנגנון רישוי והגנת קוד (Licensing & Code Protection)
- **חתימת חומרה ייחודית (Hardware Fingerprint):** יצירת מזהה מחשב בלתי ניתן לזיוף (`MachineId`) המופק באמצעות קריאות WMI מנתוני חומרה קבועים: כתובת ה-MAC של כרטיס הרשת, המספר הסידורי של הדיסק הקשיח (Disk Serial) וה-UUID של לוח האם/BIOS.
- **תקופת ניסיון מובנית (5 ימים):** בהפעלה ראשונית במחשב ללא רישיון, המערכת מייצרת חותמת זמן מקומית מוצפנת ומאפשרת שימוש מלא וחופשי למשך 5 ימים, עם חיווי ברור לגבי מספר הימים שנותרו.
- **אימות רישיון קבוע קריפטוגרפי (HMAC-SHA256):** הפקת רישיון קבוע מבוצעת על בסיס מזהה החומרה הספציפי של העמדה (`deploy/GenerateLicense.ps1`). קובץ הרישיון (`data/config/license.json`) אינו בר-העתקה למחשב אחר.
- **ערפול קוד מקצועי (Code Obfuscation):** תהליך ה-Build המאובטח (`deploy/build-release.ps1` המופעל באמצעות כלי `Obfuscar`) מבצע ערפול מלא לשמות המחלקות, המתודות והמשתנים של כל ספריות ה-DLL של הפרויקט, ומספק הגנה מפני הינדוס לאחור (Reverse Engineering) באמצעות כלים כגון dnSpy או ILSpy.
- **השהיה אוטומטית בפיתוח:** במצב פיתוח (`--dev`), מנגנון הרישוי מושהה אוטומטית ומאפשר עבודה שוטפת ובדיקות ללא הגבלה.

---

## 🏗️ ארכיטקטורת המערכת והסולושן

### דיאגרמת ארכיטקטורה

```mermaid
flowchart TB
    subgraph UI_Layer["שכבת ממשק משתמש (React 19 + TypeScript + Vite SWC + shadcn/ui)"]
        KioskApp["אפליקציית קיוסק (kiosk.html -> ui/kiosk/index.html)"]
        AdminApp["לוח בקרה למנהל (admin.html -> ui/admin/index.html)"]
        SharedUI["קומפוננטות shadcn/ui ומשותפות"]
        BridgeClient["WebBridge Client (src/bridge/WebBridgeClient.ts)"]
        
        KioskApp --> SharedUI
        AdminApp --> SharedUI
        KioskApp --> BridgeClient
        AdminApp --> BridgeClient
    end

    subgraph Presentation_Layer["LessonKiosk.Presentation"]
        WebBridgeRouter["WebMessageRouter (JSON-RPC)"]
        WebViewHostInstance["WebViewHost"]
        Commands["28 פקודות IWebCommand\n(Browse, Copy, Auth, Config, Requests)"]
        
        BridgeClient <-->|window.chrome.webview| WebBridgeRouter
        WebBridgeRouter --> Commands
        WebViewHostInstance --> WebBridgeRouter
    end

    subgraph Core_Layer["LessonKiosk.Core (Business Logic & Security)"]
        FolderTree["FolderTreeService\n(עץ תיקיות, חיפוש, גבולות נתיב)"]
        FolderPwd["FolderPasswordService\n(PBKDF2-HMAC-SHA256)"]
        AdminPwd["AdminPasswordService\n(ניהול סיסמת מנהל)"]
        FileCopy["FileCopyService\n(העתקה אטומית .partial, Ledger נפח)"]
        UsbWatcher["UsbWatcherService\n(זיהוי כוננים WM_DEVICECHANGE)"]
        ReqQueue["RequestQueueService\n(ניהול בקשות שיעורים)"]
        Recovery["CopyRecoveryService\n(ניקוי שאריות כשלים)"]
        Log["LogService\n(יומן ביקורת ואבטחה)"]
        LicenseSvc["LicenseService\n(חתימת חומרה ואימות רישיון)"]
        MachineId["MachineIdService\n(WMI: MAC, Disk Serial, Bios UUID)"]
        
        Commands --> FolderTree
        Commands --> FolderPwd
        Commands --> AdminPwd
        Commands --> FileCopy
        Commands --> UsbWatcher
        Commands --> ReqQueue
        Commands --> Recovery
        Commands --> Log
        Commands --> LicenseSvc
        LicenseSvc --> MachineId
    end

    subgraph Enforcement_Layer["LessonKiosk.Enforcement"]
        InputGuardInstance["InputGuard\n(WH_KEYBOARD_LL Hooks)"]
        Lockdown["WindowsLockdownProvider\n(חסימת מקשים, מחוות, Shell)"]
        AdminGate["AdminExitGate\n(פתיחת נעילה למנהל מורשה)"]
    end

    subgraph App_Layer["LessonKiosk.App (WPF Composition Root)"]
        Bootstrapper["AppBootstrapper (DI Container)"]
        MainWindowInstance["MainWindow"]
        
        Bootstrapper --> Core_Layer
        Bootstrapper --> Presentation_Layer
        Bootstrapper --> Enforcement_Layer
        MainWindowInstance --> WebViewHostInstance
    end
```

### פירוט פרויקטי ה-Solution

| פרויקט | תפקיד ואחריות | תלויות מרכזיות |
|---|---|---|
| **`LessonKiosk.Core`** | שכבת הליבה העסקית. ניהול עץ התיקיות, סיסמאות תיקיות, העתקה אטומית, זיהוי כפילויות, בדיקת נפח ו-Ledger, שירות התאוששות, חתימת חומרה ומנגנון רישוי וניסיון (5 ימים), ורישום לוגים. | .NET 8 Windows (`System.Management`) |
| **`LessonKiosk.Enforcement`** | מעטפת אבטחה, אינטגרציה עם Win32 API, לכידת Low-Level Keyboard Hooks (`WH_KEYBOARD_LL`), ביטול מחוות מגע בקצוות המסך, ומנגנון יציאה מנוהלת למנהל. | Win32 Interop, .NET 8 |
| **`LessonKiosk.Presentation`** | מארח ה-WebView2 ומנוע ה-WebBridge. מקבל הודעות JSON מה-JS, מפענח ומנתב אותן לפקודת ה-`IWebCommand` המתאימה, ומחזיר תגובות מובנות. | `Microsoft.Web.WebView2`, WPF |
| **`LessonKiosk.App`** | נקודת הכניסה של האפליקציה (Composition Root). הגדרת שרשרת התלויות ב-DI, בדיקת דגלי הרצה (`--dev`, `--windowed`), אתחול שירותי הנעילה והצגת החלון הראשי. | `Microsoft.Extensions.DependencyInjection`, WPF |
| **`LessonKiosk.NoiseReduction`** | מודול מורחב (שלב ב') לתמיכה בסינון והפחתת רעשי רקע באמצעות מודל בינה מלאכותית מקומי. כברירת מחדל מוזרק מנוע `NullNoiseReductionEngine`. | .NET 8 |
| **`LessonKiosk.Tests`** | פרויקט בדיקות היחידה. כולל 37 בדיקות אוטומטיות מקיפות הבודקות העתקה אטומית, סיסמאות, עץ תיקיות, מניעת זליגת נתיבים, ושירותי שחזור. | `xunit`, `Moq` |
| **`ui/`** | ממשק משתמש מודרני, נקי ונגיש ב-React 19 + TypeScript + Vite SWC + Tailwind CSS + shadcn/ui. | React, Vite, Tailwind CSS, shadcn/ui, TanStack Table |
| **`ui-legacy/`** | קוד ממשק ה-Vanilla JS ההיסטורי (נשמר לגיבוי והתייחסות). | — |

---

## 🧩 ספריית קומפוננטות ה-UI (React + shadcn/ui)

כל רכיבי הממשק ממוקמים תחת `ui/src/components/` ונבנו במודולריות מלאה:

### 1. `FileExplorer` (`ui/src/components/FileExplorer/`)
רכיב סייר קבצים נקי ומהיר מבוסס `@tanstack/react-table`:
- תמיכה במיון שמות רגיש לעברית (`localeCompare('he')`), סינון מקומי וניווט מהיר.
- ניווט בקליק על שורה, ובחירה מרובה אך ורק דרך הצ'קבוקס.
- טיפול שקוף בסיסמאות תיקייה ואינטגרציה לדיאלוג ה-PIN.
- הגבלת גבול עליון (`rootConstraint`) למניעת זליגה מעבר לתיקייה המורשית.

### 2. `OnScreenKeyboard` (`ui/src/components/OnScreenKeyboard/`)
מקלדת מגע וירטואלית רספונסיבית המעוגנת לתחתית המסך (Bottom Dock, `z-index: 9000`):
- פריסות: **עברית** (`he`), **אנגלית** (`en`), ו**מספרים** (`numeric`).
- גדלי מקשים מרווחים (Touch-friendly 48px+).
- מניעת איבוד פוקוס בלחיצה על מקש.

### 3. `PinPadModal` (`ui/src/components/PinPad/`)
מודאל לוח מקשים נומרי מעוצב להזנת קוד אחראי וסיסמת מנהל.

### 4. `StatusBar` (`ui/src/components/StatusBar/`)
שורת מצב תחתונה אלגנטית המציגה שעון מדויק בזמן אמת, **תאריך עברי מלא באותיות וגימטריה** (למשל: *ד' תשרי תשפ"ז*), שם המחשב, גרסת Windows וחיווי חיבור USB.

### 5. רכיבי `shadcn/ui` (`ui/src/components/ui/`)
רכיבי פרימיטיב קלילים, נגישים ופתוחים: `Dialog`, `Table`, `Button`, `Slider`, `Progress`, `Badge`, `Card`, `Tabs` וספריית האייקונים `lucide-react`.

---

## 📁 מבנה התיקיות בפרויקט

```text
c:\Users\temporary\Desktop\shma'ata\
├── src\
│   ├── LessonKiosk.App\               # נקודת כניסה, WPF Host, AppBootstrapper
│   ├── LessonKiosk.Core\              # לוגיקה עסקית, מודלים, שירותי קבצים ואבטחה
│   ├── LessonKiosk.Enforcement\       # Win32 Low-Level Hooks, חסימות קלט ו-Lockdown
│   ├── LessonKiosk.Presentation\      # WebViewHost, WebBridge, פקודות IWebCommand
│   ├── LessonKiosk.NoiseReduction\    # מודול סינון רעשים ב-AI (שלב ב')
│   └── LessonKiosk.Tests\             # 37 בדיקות יחידה מקיפות (xUnit & Moq)
├── ui\                                # ממשק משתמש מודרני ב-React 19 + TypeScript + Vite SWC + shadcn/ui
│   ├── src\                           # קוד מקור (bridge, components, kiosk, admin, store)
│   ├── package.json                   # תלויות הפרויקט
│   ├── vite.config.ts                 # קונפיגורציית Vite Multi-Page
│   ├── tailwind.config.js             # הגדרות עיצוב Slate & Royal Blue
│   └── components.json                # הגדרות shadcn/ui
├── ui-legacy\                         # קוד ממשק ה-Vanilla JS ההיסטורי (שמור לגיבוי והתייחסות)
├── data\                              # תיקיית נתונים מקומית (נוצרת אוטומטית בהרצה)
│   ├── lessons\                       # ספריית שיעורי התורה המרכזית של העמדה
│   ├── pending\                       # קבצי שמע של בקשות שממתינות לאישור
│   ├── config\                        # קבצי הגדרות (admin_hash.json, folder_passwords.json, license.json, trial.json, enforcement.json)
│   └── logs\                          # יומני פעילות ואבטחה יומיים
├── deploy\                            # סקריפטי פריסה, אבטחה והקשחת Windows
│   ├── setup-kiosk-user.ps1           # יצירת משתמש מוגבל והגדרת AutoLogon
│   ├── configure-shell-launcher.ps1   # הגדרת האפליקציה כ-Shell של Windows
│   ├── build-release.ps1              # בניית גרסת Release מעורפלת ומאובטחת (Obfuscar)
│   ├── obfuscar.xml                   # קונפיגורציית ערפול קוד (Obfuscar)
│   ├── GenerateLicense.ps1            # הפקת רישיון קבוע לפי חומרת המחשב
├── docs\                              # תיעוד, אפיונים וסקיצות עיצוב
│   ├── specs\                         # מסמכי אפיון וארכיטקטורה מפורטים
│   ├── מדריך פריסה והתקנה - שמעתא.md   # מדריך פריסה מפורט צעד-אחר-צעד
│   └── design-mockups\                # סקיצות עיצוב וגרפיקה היסטורית
├── Directory.Build.props              # הגדרות בנייה כלליות (ביטול בדיקת NuGet ברשת)
├── LessonKiosk.sln                    # קובץ ה-Solution של Visual Studio
└── run.bat / run.ps1                  # סקריפטים מהירים להרצה במצב פיתוח
```

---

## 💻 הוראות הרצה, פיתוח ובדיקות

### דרישות קדם למחשב הפיתוח
- מערכת הפעלה **Windows 10 / 11 (64-bit)**
- **.NET 8 SDK** (גרסה 8.0 ומעלה)
- **Node.js LTS (v20+) ו-npm** (לפיתוח ובניית ממשק המשתמש)
- **Microsoft Edge WebView2 Runtime** (מותקן כברירת מחדל ב-Windows 10/11)

### הרצה במצב פיתוח (Dev Mode)
במצב פיתוח, האפליקציה נפתחת כחלון רגיל בגודל 1280x820, עם כפתור סגירה (X), ניתנת להזזה ולמזעור, ו**ללא הפעלת ה-Keyboard Hooks**, כך ששולחן העבודה שלכם נשאר חופשי ובטוח:

```powershell
# הרצה רגילה במצב פיתוח (מתוך תיקיית השורש):
dotnet run --project src/LessonKiosk.App -- --dev
```

### דגלי שורת פקודה נתמכים
- `--dev` או `--windowed`: מפעיל את האפליקציה במצב חלון בדיקה בטוח ואינו מתקין את נעילת המקלדת.
- `--disable-gpu`: מבטל האצת חומרה גרפית ב-WebView2. מומלץ למחשבי קיוסק ישנים בעלי מאיצים גרפיים חלשים.

### קיצורי דרך למפתחים ובודקים (Dev Mode בלבד)
- **`Ctrl + Shift + D` (או `Ctrl + Alt + D`):**  
  מפעיל/מכבה זיהוי כוננים פנימיים (כמו `C:\` או `D:\`) ככונני USB לצורכי בדיקות, ומעביר מיידית את העמדה ממסך ההמתנה למסך בחירת והעתקת השיעורים גם ללא חיבור דיסק-און-קי פיזי. כולל חיווי ויזואלי (Toast) ועדכון כותרת החלון.

### פיתוח ובניית ממשק המשתמש (React UI)
```powershell
# כניסה לתיקיית הממשק:
cd ui

# הרצת שרת פיתוח מקומי מהיר (HMR עם SWC):
npm run dev

# בניית תוצרי פרודקשן (Multi-Page Build עבור WebView2):
npm run build
```

### הרצת בדיקות יחידה (Unit Tests)
הסולושן כולל 37 בדיקות יחידה המכסות את כלל שירותי הליבה, ההעתקה האטומית, גיבובי הסיסמאות ומניעת זליגת נתיבים:

```powershell
dotnet test
```

תוצאה מצופה:
```text
Passed!  - Failed:     0, Passed:    37, Skipped:     0, Total:    37, Duration: 456 ms - LessonKiosk.Tests.dll (net8.0)
```

---

## 🚀 פריסה והתקנה בעמדת ייצור (Production)

> [!IMPORTANT]
> סיסמת ברירת המחדל הראשונית של המנהל מוגדרת כ-`admin`. חובה להחליף אותה מיד עם ההתקנה הראשונית דרך לשונית "הגדרות" בממשק הניהול!

### 1. בניית חבילת הפצה מוגנת ומעורפלת (Obfuscated Release Build)
להגנה מפני העתקה והינדוס לאחור (Reverse Engineering), מומלץ להריץ את סקריפט הבנייה המאובטח מתוך תיקיית השורש:
```powershell
powershell -ExecutionPolicy Bypass -File deploy\build-release.ps1
```
סקריפט זה מבצע קימפול Release עצמאי (Self-Contained), מפעיל את מנוע ה-Obfuscar לערפול ספריות ה-DLL של הפרויקט, ומייצר בתיקיית `publish/` חבילה מוגנת הכוללת את `LessonKiosk.App.exe`, ממשק ה-`ui/`, וספריות הריצה — **ללא צורך בהתקנת .NET SDK במחשב היעד!**

*(לחלופין, לבנייה מהירה ללא ערפול: `dotnet publish src/LessonKiosk.App -c Release -r win-x64 --self-contained -o ./publish`)*

העתק את תוכן תיקיית `publish/` אל מחשב הקיוסק למיקום קבוע (למשל: `C:\LessonKiosk\`).

### 2. הפקת רישיון קבוע למחשב העמדה (Hardware License)
לאחר העתקת הקבצים למחשב הקיוסק, פתח PowerShell והרץ את סקריפט הרישוי:
```powershell
powershell -ExecutionPolicy Bypass -File deploy\GenerateLicense.ps1 -KioskDir "C:\LessonKiosk" -Customer "שם המוסד"
```
הסקריפט יזהה את חומרת המחשב (MAC, דיסק, BIOS), יפיק חתימה קריפטוגרפית (HMAC-SHA256) וישמור את קובץ הרישיון ב-`data/config/license.json`.
*(הערה: אם לא הופק רישיון, המערכת תאפשר תקופת ניסיון אוטומטית של 5 ימים).*

### 3. הגדרת ספק הנעילה (Lockdown Provider)
וודא שבתיקיית `data/config/` במחשב הקיוסק קיים הקובץ `enforcement.json` המגדיר עבודה בתצורת קיוסק ייצור מלא:
```json
{
  "Provider": "ShellLauncher"
}
```

### 4. הקשחת מערכת ההפעלה (Windows Hardening)
פתח חלון PowerShell תחת הרשאות מנהל (**Run as Administrator**) והרץ את סקריפטי הפריסה מתיקיית `deploy/`:

1. **יצירת משתמש קיוסק מוגבל והפעלת כניסה אוטומטית (Auto-Logon):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File deploy\setup-kiosk-user.ps1 -UserName "KioskUser" -Password "KioskPassword123!"
   ```
2. **הגדרת האפליקציה כ-Shell Launcher (החלפת Explorer.exe):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File deploy\configure-shell-launcher.ps1 -UserName "KioskUser" -AppPath "C:\LessonKiosk\LessonKiosk.App.exe"
   ```

*למדריך פריסה מלא ומפורט צעד-אחר-צעד, ראו [מדריך פריסה והתקנה - שמעתא.md](file:///c:/Users/temporary/Desktop/shma'ata/docs/מדריך%20פריסה%20והתקנה%20-%20שמעתא.md).*

---

## 🚨 פתחי מילוט ותפעול תקלות

במצב קיוסק מלא, המשתמש נעול לחלוטין בתוך האפליקציה. לצורך עבודות תחזוקה, עדכון שיעורים או יציאה ל-Windows:

1. **פתיחת מסך כניסת מנהל:**
   - לחץ על צירוף המקשים: `Ctrl + Alt + Shift + X`.
2. **הזנת סיסמת המנהל:**
   - הזן את סיסמת המנהל ולחץ אישור.
3. **יציאה מבוקרת ל-Windows:**
   - בממשק הניהול, בתחתית לשונית "הגדרות" (או בלחיצה על כפתור "יציאה למנהל מערכת"), אשר את היציאה.
   - המערכת תשחרר מיידית את כל ה-Keyboard Hooks, תסגור את תהליך הקיוסק ותאפשר גישה לשולחן העבודה לצורכי תחזוקה.

---

## ⚙️ הגדרות וקונפיגורציה

- **קובץ מיתוג וממשק:** `ui/shared/config.json`
  ```json
  {
    "institutionName": "ישיבת שמעתא",
    "kioskWelcomeText": "חבר כונן USB כדי להתחיל",
    "usbDestinationFolder": "שיעורים שהועתקו",
    "allowedAudioExtensions": [".mp3", ".wav", ".m4a", ".flac", ".aac"]
  }
  ```
- **קובץ סיסמת מנהל מגובבת:** `data/config/admin_hash.json`
  נשמר בצורה מאובטחת ומגובבת (PBKDF2) בעת החלפת סיסמה במסך הניהול.
- **קובץ סיסמאות לתיקיות מוגנות:** `data/config/folder_passwords.json`
  מכיל את מזהי התיקיות וה-Hash התואם לכל תיקייה נעולה.
- **קובץ רישיון קבוע:** `data/config/license.json`
  מכיל את חתימת ה-HMAC-SHA256, מזהה החומרה של העמדה ושם המוסד (מופק באמצעות `deploy/GenerateLicense.ps1`).
- **קובץ מעקב תקופת ניסיון:** `data/config/trial.json`
  נוצר אוטומטית בהפעלה ראשונה ומאפשר 5 ימי שימוש חינם ללא רישיון.
- **קובץ הגדרת ספק נעילה:** `data/config/enforcement.json`
  קובע את מודל הנעילה המופעל (`{"Provider": "ShellLauncher"}` במחשב ייצור).
- **יומני פעילות:** `data/logs/audit_yyyy-MM-dd.log`
  כל פעולת העתקה, כניסת מנהל, אירועי רישוי או ניסיון גישה חריג מתועדים בקובץ לוג יומי מקומי.

---

## 🌐 סביבת הפעלה אופליין ונטפרי

פרויקט שמעתא תוכנן מיומו הראשון לפעול בסביבות תורניות סגורות הרמטית וללא חיבור לאינטרנט:
- כל הגופנים (Fonts), הסמלים (Icons), וקבצי העיצוב (CSS/JS) שמורים מקומית בתוך הפרויקט (ללא קריאות ל-Google Fonts או ל-CDNs חיצוניים).
- בקובץ `Directory.Build.props` מוגדר `<NuGetAudit>false</NuGetAudit>` על מנת למנוע שגיאות ואזהרות תלות רשת (`NU1900`) בעת בנייה או הרצה במחשבים המחוברים לסינון "נטפרי" או במחשבים מנותקי רשת.

---

**נכתב ופותח בעזרת ה' עבור מוסדות התורה והישיבות הקדושות.**
