# תוכנית יישום: בנייה מחדש של ה-UI ב-React 19 + TypeScript + Vite SWC

## תיאור המטרה (Goal Description)
בנייה מחדש מלאה ומודרנית של ממשק המשתמש של מערכת **שמעתא** (LessonKiosk), בהתבסס על ארכיטקטורת React 19, TypeScript, Vite עם פלאגין SWC, וסגנון נקי, נגיש ומהיר המבוסס על Tailwind CSS ו-shadcn/ui (פלטת Slate מודרנית עם Royal Sapphire Blue).

הממשק החדש מחליף את קוד ה-Vanilla JS ההיסטורי (שנשמר ב-`ui-legacy/`) תוך שימור מלא של כל הלוגיקה העסקית, תאימות הרמטית למעטפת ה-WPF / WebView2, תמיכה במסכי מגע (Touch-First), ומערכת עשירה של נתוני Mock לפיתוח מהיר בדפדפן.

---

## סקירת משתמש נדרשת (User Review Required)

> [!IMPORTANT]
> **הפרדה מלאה ב-Multi-Page Application (MPA):** שני עמודי כניסה עצמאיים, `kiosk/index.html` ו-`admin/index.html`, כדי למנוע זליגת זיכרון/סיסמאות בין סשן תלמיד לסשן מנהל.

> [!WARNING]
> **שינוי C# קטן ומאושר – Virtual Host במקום `file://`.**
> Vite מפיק `<script type="module" crossorigin>`, ש-Chromium חוסם מ-`file://`. לכן ב-[`WebViewHost.cs`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Presentation/WebViewHost.cs) נמפה `https://ui.kiosk/` לתיקיית ה-UI (`SetVirtualHostNameToFolderMapping`, בדומה ל-`media.kiosk` הקיים), ונעדכן את ה-whitelist (`_allowedKioskUrl`/`_allowedAdminUrl`), את `NavigateToKiosk/Admin` ואת בדיקת `EndsWith("/kiosk/index.html")`. מבנה הנתיבים (`/kiosk/index.html`, `/admin/index.html`) נשאר זהה, כך ש-`Assert.Contains("kiosk/index.html", Page.Url)` ב-B1 ממשיך לעבוד.
> טסטי Playwright הקיימים משתמשים ב-`--allow-file-access-from-files` ולכן היו מסתירים את הבעיה. בטסטים החדשים נריץ מול שרת סטטי/`vite preview`.

> [!NOTE]
> **בנייה:** `npm run build` ידני. `LessonKiosk.App.csproj` יעתיק `ui\dist\**` ל-`$(TargetDir)ui\` ויפיק `<Warning>` ברור אם `ui\dist\kiosk\index.html` חסר. `deploy/build-release.ps1` יריץ `npm ci && npm run build` לפני ה-publish (המשתמש מריץ אותו ידנית, בהתאם ל-`GEMINI.md`).

---

## החלטות שהתקבלו (Decisions Log)

| נושא | החלטה |
| :--- | :--- |
| טעינת ה-UI | Virtual Host `https://ui.kiosk/` (שינוי C# קטן) |
| Upload Pane | **מחוץ ל-v1**. ב-legacy זה היה שלד ריק (`elUploadFileInput` לא בשימוש) וגם אין פקודת העלאה ב-C# |
| מיתוג | פלטה קבועה (Slate + Sapphire); רק שם המוסד והלוגו (`studioName`, `logoPath`) נטענים מ-`getConfig` |
| Build | ידני; אזהרת MSBuild אם `dist` חסר |
| פונטים | אופליין מלא: Heebo דרך `@fontsource` (ללא Google Fonts), כי העמדה פועלת ב-NetFree |
| תאריך עברי | `Intl.DateTimeFormat('he-u-ca-hebrew')` המובנה ב-WebView2, ללא אלגוריתם ידני |
| נכסים | העתקת `crest.png`/`logo.svg`/`app.ico`/סמלי מוסדות מ-`ui-legacy/shared/assets` ל-`ui/public/assets` (`crest.png` כבד, ~2MB, יידחס) |
| בדיקות | ראו "אסטרטגיית בדיקות" בהמשך |

> [!NOTE]
> מסמך [`ארכיטקטורה_מוצעת_React.md`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/docs/specs/ארכיטקטורה_מוצעת_React.md) מיושן (`src-ui/`, Vanilla CSS, עיטורי זהב) ויסומן **Superseded** ע"י תוכנית זו. גם ספירת "28 פקודות" ב-README מיושנת: בפועל **37** פקודות ו-11 אירועים.

---

## שינויים מוצעים (Proposed Changes)

```mermaid
flowchart TB
    subgraph UI_Architecture["UI Architecture (ui/)"]
        subgraph Entries["MPA Entry Points"]
            KioskHTML["kiosk/index.html"]
            AdminHTML["admin/index.html"]
        end

        subgraph Core_Bridge["Bridge & Communication"]
            Types["bridgeTypes.ts (37 Commands + 11 Events)"]
            Client["WebBridgeClient.ts (Promise IPC + Events)"]
            Mock["browserMock.ts (Full Offline Mock)"]
        end

        subgraph Shared_Components["Shared UI Components"]
            StatusBar["StatusBar (Live Clock + Hebrew Gematria Date)"]
            OSK["OnScreenKeyboard (Touch Dock: He / En / Num)"]
            PinPad["PinPadModal (Secure Numeric PIN)"]
            FileExplorer["FileExplorer (TanStack Table + Hebrew Sort)"]
            ShadcnUI["shadcn/ui (Button, Dialog, Card, Input, etc.)"]
        end

        subgraph Kiosk_Module["Kiosk Application"]
            KioskStore["useKioskStore (USB, Selection, Copy State)"]
            Inactivity["useInactivityTimer (100s + 20s Modal)"]
            Views["Views: Idle -> Main -> Copy / Request"]
            CopyModals["CopyProgressModal & FloatingCopyWidget"]
        end

        subgraph Admin_Module["Admin Application"]
            AdminStore["useAdminStore (Panes, Audio Player)"]
            Panes["Panes: Dashboard, Folders, Requests, Settings, Logs"]
        end

        KioskHTML --> Kiosk_Module
        AdminHTML --> Admin_Module
        Kiosk_Module --> Shared_Components
        Admin_Module --> Shared_Components
        Kiosk_Module --> Core_Bridge
        Admin_Module --> Core_Bridge
    end

    subgraph CSharp_Host["C# .NET 8 / WPF Host"]
        WebView["WebView2 (WebViewHost.cs)"]
        Router["WebMessageRouter.cs"]
        Core_Bridge <-->|window.chrome.webview| WebView
        WebView --> Router
    end
```

---

### שלב א': תשתית ה-Build, ה-MPA והתקשורת (Phase 1)

#### [MODIFY] [`ui/vite.config.ts`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/vite.config.ts)
- Rollup Multi-Page Inputs: `kiosk` → `kiosk/index.html`, `admin` → `admin/index.html` (קבצי ה-HTML יושבים בתיקיות `ui/kiosk/` ו-`ui/admin/`).
- `base: './'` ו-`build.outDir = 'dist'`. תוצר: `dist/kiosk/index.html`, `dist/admin/index.html`, `dist/assets/*`.
- Vitest: `test: { environment: 'jsdom', setupFiles: ['./src/test/setup.ts'] }`.

#### [DELETE] `ui/index.html` (ברירת המחדל של Vite) ו-`src/App.tsx`, `App.css`

#### [MODIFY] `ui/package.json`
- תלויות חדשות: `@radix-ui/*` (לפי הרכיבים), `class-variance-authority`, `@fontsource/heebo`.
- Dev: `vitest`, `jsdom`, `@testing-library/react`, `@testing-library/user-event`, `@testing-library/jest-dom`.
- ווידוא תאימות shadcn CLI מול Tailwind v3 (אחרת התקנת רכיבים ידנית).

#### [MODIFY] [`src/LessonKiosk.Presentation/WebViewHost.cs`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Presentation/WebViewHost.cs)
- `SetVirtualHostNameToFolderMapping("ui.kiosk", _uiRootPath, Allow)`.
- `_allowedKioskUrl`/`_allowedAdminUrl` → `https://ui.kiosk/kiosk/index.html` / `https://ui.kiosk/admin/index.html`; עדכון `NavigateToKiosk/Admin` ובדיקת `EndsWith` בשורה ~320.
- שמירה על שאר ה-Lockdown ללא שינוי. ייבדק ע"י `dotnet build` ו-`dotnet test` (B1).

#### [MODIFY] [`src/LessonKiosk.App/LessonKiosk.App.csproj`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.App/LessonKiosk.App.csproj)
- `CopyUiFiles` ו-`CopyUiToPublish` מעתיקים `..\..\ui\dist\**\*.*`.
- `<Warning>` אם `ui\dist\kiosk\index.html` לא קיים.

#### [NEW] `ui/src/bridge/bridgeTypes.ts`
- הגדרת ממשקי TypeScript מלאים וקפדניים עבור:
  - נתוני כונן USB (`UsbDrive`)
  - נתוני קובץ שיעור (`LessonFile`) וצומת תיקייה (`FolderNode`)
  - נתוני התקדמות העתקה (`CopyProgressEvent`, `CopyJob`)
  - נתוני בקשת שיעור (`PendingLessonRequest`)
  - נתוני קונפיגורציית מערכת (`KioskConfig`, `SystemInfo`)
  - טיפוסי כל 37 הפקודות (`ActionName`) והארגומנטים שלהן, נגזרים מ-`IWebCommand.Action` ב-C# ולא מה-Mock הישן (שהכיל פקודות לא קיימות כמו `getFolders`, `getAdminLogs`, `getSystemStats`)
  - טיפוסי כל 11 אירועי ה-Push מ-C#

#### [NEW] `ui/src/bridge/WebBridgeClient.ts`
- מימוש מחלקת ה-Client עם מנגנון `send<T>(action, payload): Promise<T>`.
- ניהול פסק זמן (Timeout) מותאם: 60 שניות לפעולות עץ וחיפוש, 30 שניות לשאר הפעולות.
- מנגנון רישום לאירועים `on(event, handler)` ו-`off(event, handler)`.
- זיהוי אוטומטי של סביבת דפדפן וטעינת ה-Mock בעת היעדר `window.chrome.webview`.

#### [NEW] `ui/src/bridge/browserMock.ts`
- Mock מקיף לסביבת פיתוח מקומית:
  - הדמיית כונן USB (כולל תמיכה בטוגל `devToggleInternalDrives`).
  - הדמיית עץ תיקיות עשיר עם שיעורים, גדלים, וזמנים.
  - הדמיית אימות סיסמת מנהל וסיסמאות תיקייה.
  - הדמיית תהליך העתקה עם התקדמות באחוזים ואירועי `copyProgress`.
  - הדמיית בקשות תלמידים והגדרות מערכת.

---

### שלב ב': קומפוננטות הליבה המשותפות (Phase 2)

#### [NEW] `ui/src/components/ui/` (רכיבי shadcn/ui)
- רכיבי בסיס נקיים ומעוצבים:
  - `button.tsx`, `dialog.tsx`, `card.tsx`, `badge.tsx`, `table.tsx`, `input.tsx`, `checkbox.tsx`, `progress.tsx`, `slider.tsx`, `tabs.tsx`.

#### [NEW] `ui/src/components/StatusBar/`
- [`StatusBar.tsx`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/src/components/StatusBar/StatusBar.tsx):
  - סרגל תחתון אלגנטי בעיצוב Slate כהה ומודרני.
  - שעון חי המתעדכן כל שנייה.
  - תאריך עברי מלא ומדויק באותיות וגימטריה (למשל: *ד' תשרי תשפ"ז*).
  - חיווי מצב כונן USB מחובר (שם כונן, שטח פנוי בירוק/אדום).
  - הצגת שם המחשב וגרסת האפליקציה.
- `hebrewDate.ts`: עטיפה דקה סביב `Intl.DateTimeFormat('he-u-ca-hebrew')` (גימטריה מובנית, ללא אלגוריתם ידני). בדיקת Vitest על תאריכים ידועים. הערה: ללא שקיעה/צאת הכוכבים (תואם ל-legacy).

#### [NEW] `ui/src/components/OnScreenKeyboard/`
- [`OnScreenKeyboard.tsx`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/src/components/OnScreenKeyboard/OnScreenKeyboard.tsx):
  - מקלדת מגע בעוגן תחתון עם אנימציית החלקה רכה (`z-index: 9000`).
  - פריסות מקשים מרווחים (Touch 48px+):
    - עברית מלאה (`he`)
    - אנגלית (`en`)
    - מספרים וסימנים (`num`)
  - ניהול פוקוס מובנה: לחיצה על מקש וירטואלי אינה גורמת ל-`blur` של שדה הקלט.
  - תמיכה בהצגה/הסתרה חכמה לפי פוקוס שדות קלט.

#### [NEW] `ui/src/components/PinPad/`
- [`PinPadModal.tsx`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/src/components/PinPad/PinPadModal.tsx):
  - חלון דיאלוג מודאלי צף (`z-index: 10000; position: fixed`) להזנת קוד PIN נומרי.
  - ספרות 0-9 גדולות, כפתור מחיקה מהירה (`Backspace`) וכפתור אישור.
  - תמיכה במצב סיסמת מנהל (פתיחת מסך הניהול) ובמצב קוד אחראי (פתיחת תיקייה מוגנת).
  - חיווי שגיאה מונפש בעת סיסמה שגויה (Shake animation).

#### [NEW] `ui/src/components/FileExplorer/`
- [`FileExplorer.tsx`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/src/components/FileExplorer/FileExplorer.tsx):
  - סייר קבצים היברידי: עץ תיקיות עליון/צדי + טבלת תוכן מבוססת `@tanstack/react-table`.
  - **מוסכמת ה-UX הקריטית:** לחיצה על שורת תיקייה מנווטת לתוכה; סימון צ'קבוקס בוחר אותה לצורך העתקה.
  - **מיון עברי טבעי:** מיון שמות תיקיות וקבצים באמצעות `localeCompare('he')`.
  - **מניעת Race Conditions:** שימוש ב-`sequenceId` ומזהה בקשה בטעינה אסינכרונית של תוכן תיקיות.
  - אינטגרציה שקופה לתיקיות מוגנות (פתיחת `PinPadModal` לשחרור נעילה).
  - שורת Breadcrumbs לניווט מהיר אחורה.
  - שורת חיפוש וסינון מקומי מהיר בתיקייה הפעילה.

---

### שלב ג': אפליקציית הקיוסק (Phase 3 - Kiosk Application)

#### [NEW] `ui/kiosk/index.html` & `ui/src/kiosk/main.tsx` & `ui/src/kiosk/KioskApp.tsx`
- שלד האפליקציה הראשי של הקיוסק.
- ניהול מעברי תצוגה מונפשים ורכים בין המסכים:
  - `IdleView`: מסך המתנה פתיחה כשאין דיסק-און-קי מחובר. מציג לוגו יוקרתי, שעון, והודעות מערכת נגללות (Announcement Ticker).
  - `MainView`: מסך ראשי המוצג מייד עם חיבור דיסק-און-קי. כולל כותרת ברכה, שורת חיפוש מהירה (מ-4 תווים ומעלה), ו-2 כרטיסי פעולה ברורים: "בחירת שיעורים והעתקה ל-USB" ו"הגשת שיעור חדש מעמדתך".
  - `CopyView`: מסך העתקת השיעורים הראשי. שילוב ה-`FileExplorer`, סרגל תחתון המציג את כמות הפריטים שנבחרו, סך הנפח, סרגל תפוסה גרפי של ה-USB, וכפתור העתקה בולט בכחול רויאל (`#2563EB`).
  - `RequestView`: טופס הגשת שיעור מתוך ה-USB של התלמיד אל מאגר הבקשות לאישור המנהל.

#### [NEW] `ui/src/kiosk/store/useKioskStore.ts`
- ניהול State מרכזי ב-Zustand:
  - רשימת כוננים וכונן יעד נבחר.
  - מפת קבצים ותיקיות מסומנים.
  - חישוב אוטומטי של סך הבתים לבחירה ובדיקת חריגה מנפח הדיסק.
  - משימת העתקה פעילה, אחוזי התקדמות, מהירות וזמן נותר.
  - איפוס מלא של הסשן בעת ניתוק הדיסק או יציאה.

#### [NEW] `ui/src/kiosk/store/useInactivityTimer.ts`
- טיימר אי-פעילות חכם (100 שניות ללא נגיעה במסך -> הקפצת דיאלוג אזהרה ל-20 שניות -> איפוס סשן וחזרה למסך ה-Idle).

#### [NEW] `ui/src/kiosk/modals/`
- `CopyProgressModal.tsx`: מודאל התקדמות העתקה עם אחוזים, קצב העברה, זמן משוער, וכפתור מזעור ברקע.
- `FloatingCopyWidget.tsx`: ווידג'ט צף קטן בתחתית המסך כאשר ההעתקה ממשיכה ברקע (מאפשר לתלמיד להמשיך לדפדף ולהוסיף קבצים דרך `appendCopy`).
- `DestChoiceModal.tsx`: מודאל בחירת תיקיית יעד ב-USB (שורש או תיקייה ספציפית).

---

### שלב ד': אפליקציית הניהול (Phase 4 - Admin Application)

#### [NEW] `ui/admin/index.html` & `ui/src/admin/main.tsx` & `ui/src/admin/AdminApp.tsx`
- שלד לוח הבקרה למנהל:
  - סרגל צד מעוצב עם סמל המוסד/שמעתא.
  - כפתור יציאה מאובטחת וחזרה לקיוסק (`logoutAdmin`).
  - כפתור יציאה לתחזוקת Windows (`requestMaintenanceExit`).

#### [NEW] `ui/src/admin/panes/`
- `DashboardPane.tsx`: 4 כרטיסי KPI מרכזיים (סך שיעורים, מקום פנוי, בקשות ממתינות, יומן אחרון) וטבלת בקשות אחרונות.
- `FoldersPane.tsx`: סייר ניהול תיקיות השיעורים — יצירת תיקייה, שינוי שם, מחיקה, והגדרת סיסמאות מוגנות.
- `RequestsPane.tsx`: ניהול בקשות שיעורים ממתינות, אישור/דחייה, ונגן שמע מעוגן עם Scrubber לבקרת איכות לפני אישור.
- ~~`UploadPane.tsx`~~ — מחוץ ל-v1 (אין backend; ב-legacy היה שלד ריק). הכפתור `btn-upload-to-folder` ב-FoldersPane לא ייכלל.
- `SettingsPane.tsx`: שינוי נתיב שורש השיעורים, סיסמת מנהל, עריכת הודעות מערכת ומיתוג.
- `LogsPane.tsx`: צפייה ביומן הפעילות והאירועים של המערכת.

---

## תוכנית אימות ובדיקות (Verification Plan)

### בדיקות אוטומטיות (Automated Verification)
1. **בדיקת קומפילציה ובנייה של ה-UI (Vite & TypeScript):**
   ```powershell
   cd ui
   npm run build
   ```
   *ווידוא:* פקודת ה-build מסתיימת בהצלחה (Exit code 0), ללא שגיאות TypeScript, ומייצרת:
   - `ui/dist/kiosk/index.html`
   - `ui/dist/admin/index.html`
   - נכסי ה-CSS וה-JS בתוך `ui/dist/assets/` עם נתיבים יחסיים תקינים.

2. **בדיקת קומפילציה של ה-Backend (.NET 8):**
   ```powershell
   dotnet build
   ```
   *ווידוא:* פרויקטי ה-C# וה-WPF מתקמפלים בהצלחה, יעד ה-`CopyUiFiles` מעתיק את תוצרי ה-dist ל-bin, ואין התנגשויות.
   *(בהתאם לכללי הפרויקט: אין להריץ `dotnet publish`).*

3. **בדיקות C# (Backend בלבד):**
   ```powershell
   dotnet test --filter "Category!=UI"
   ```
   *ווידוא:* בדיקות הליבה וה-WebBridge עוברות (כולל B1 לאחר שינוי ה-Virtual Host).

4. **בדיקות Frontend חדשות:**
   ```powershell
   cd ui; npm test
   ```
   *ווידוא:* Vitest + Testing Library עוברים (תאריך עברי, מיון עברי, `useKioskStore`, `FileExplorer`, `PinPadModal`, טיימר חוסר פעילות).

### אסטרטגיית בדיקות (UI Tests)
- **גישה:** הטסטים הישנים (Playwright, סלקטורי `#id` של ה-DOM הישן) **לא** נשמרים כחוזה. React לא יחקה את ה-DOM הישן.
- **בזמן הפיתוח:** `PlaywrightFixture` מצביע זמנית על `ui-legacy/` (נתיבי `../shared/` שם עדיין תקינים), עם `--allow-file-access-from-files`, כך שהסוויטה לא נשברת.
- **בסיום כל מסך:** בדיקות Vitest מקומיות לפי התנהגות משתמש (role/text, `data-testid` רק בהכרח).
- **בסיום המעבר:** מחיקת `Ui/Kiosk` ו-`Ui/Admin` הישנים, וכתיבת מספר קטן של בדיקות זרימה (Playwright מול `vite preview`): חיבור USB → בחירה → העתקה; כניסת מנהל. ה-Mock של הטסטים ייגזר מאותו `browserMock.ts` כדי למנוע סטייה מה-API האמיתי.

### בדיקה ידנית (Manual Verification)
1. **הרצה עצמאית בדפדפן (Dev Server & Mock):**
   - הרצת `npm run dev` ב-`ui/`.
   - פתיחת `http://localhost:5173/kiosk/` — בדיקת מסך ה-Idle, בדיקת טוגל כוננים פנימיים (`devToggleInternalDrives`), ניווט בסייר הקבצים, סימון קבצים, והפעלת מודאל העתקה.
   - פתיחת `http://localhost:5173/admin/` — בדיקת לוח הבקרה, מעבר בין הלשוניות, ונגן האודיו.
2. **הרצה משולבת בתוך מעטפת ה-WPF (במצב פיתוח):**
   - הרצת `dotnet run --project src/LessonKiosk.App -- --dev`.
   - ווידוא שה-WebView2 טוען את הממשק החדש בצורה חלקה, שהשעון והתאריך העברי פועלים בזמן אמת, ושחיבור כונן USB מעביר אוטומטית למסך הבחירה.
