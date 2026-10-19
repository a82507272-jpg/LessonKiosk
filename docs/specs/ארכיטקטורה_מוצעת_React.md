# ארכיטקטורה מוצעת - ממשק משתמש ב-React (Proposed React Architecture)

מסמך זה מגדיר את תוכנית הבנייה מחדש של ממשק המשתמש (UI) של מערכת **שמעתא** באמצעות **React, TypeScript ו-Vite**.

---

## 1. עקרונות תכנון ואינטגרציה מול המעטפת (C# / WebView2)

### תאימות מלאה ל-Lockdown ול-Whitelist הקיים
המארח [`WebViewHost.cs:L128-L136`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Presentation/WebViewHost.cs#L128-L136) מגדיר שתי כתובות URL מורשות בלבד:
* `.../ui/kiosk/index.html`
* `.../ui/admin/index.html`

**החלטה ארכיטקטונית:**
נבנה את המערכת כפרויקט **Vite Multi-Page Application (MPA)**. תהליך ה-Build יפיק שני קובצי HTML סופיים באותם הנתיבים המדויקים, תוך שמירה על שיתוף קוד, ספריות קומפוננטות ו-Bundle אופטימלי.
בזכות מבנה זה:
* **אין צורך בשינוי קוד ב-C# ובמנגנון ה-Security Lockdown.**
* הפרדה מוחלטת של ה-Memory וה-DOM בין סשן תלמידים רגיל לבין סשן מנהל (הגנה מפני זליגת סיסמאות ומצב בזיכרון).

---

## 2. חבילת הטכנולוגיות (Tech Stack)

| רכיב | טכנולוגיה | שיקולים ויתרונות |
| :--- | :--- | :--- |
| **Framework** | **React 18 / 19** | פיתוח הצהרתי, קומפוננטות מודולריות, ניהול Life-Cycle מבוסס Hooks. |
| **שפה** | **TypeScript** | הגדרת טיפוסים (Type Safety) קשיחה לכל פקודות ה-WebBridge, אירועי ה-Push ומודלי הנתונים. |
| **כלי בנייה** | **Vite** | זמני עלייה מיידיים בפיתוח מקומי (HMR), תמיכה טבעית ב-Multi-Page Build ותוצרי קוד קלים. |
| **ניהול מצב** | **Zustand** | ספריית State פשוטה, קלת משקל ומהירה מאוד, מושלמת לניהול משימות העתקה, כוננים וטיימרים ללא Re-renders מיותרים. |
| **עיצוב וסגנון** | **Vanilla CSS + CSS Modules** | שימור מלא של משתני העיצוב היוקרתיים מ-[`theme.css`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/theme.css) ללא תקורת Runtime. |
| **אודיו** | **Web Audio / HTML5 Audio** | נגן שיעורים ייעודי עם גל קול מונפש, Scrubber מדויק ושליטה במהירות. |

---

## 3. מבנה תיקיות הפרויקט המוצע (`src-ui/`)

קוד המקור של ה-React יישמר בתיקייה ייעודית בשם `src-ui/`, כאשר פקודת ה-Build תפלוט את התוצרים ישירות אל תיקיית `ui/` המקורית:

```text
src-ui/
├── package.json
├── tsconfig.json
├── vite.config.ts                     # הגדרת Multi-Page עבור kiosk ו-admin
├── kiosk.html                         # Entry point עבור הקיוסק
├── admin.html                         # Entry point עבור הניהול
└── src/
    ├── bridge/                        # שכבת תקשורת C# Type-Safe
    │   ├── WebBridgeClient.ts         # המחלקה שמנהלת את ה-IPC
    │   ├── bridgeTypes.ts             # הגדרת ממשקי Typescript לפקודות ואירועים
    │   ├── browserMock.ts             # Mock נתונים לסביבת פיתוח בדפדפן
    │   └── useWebBridge.ts            # Hooks לשימוש בקומפוננטות
    ├── shared/                        # ספריות וקומפוננטות משותפות
    │   ├── components/
    │   │   ├── FileExplorer/          # סייר קבצים מודולרי
    │   │   │   ├── FileExplorer.tsx
    │   │   │   ├── FileExplorerTree.tsx
    │   │   │   ├── FileExplorerTable.tsx
    │   │   │   ├── FileExplorerBreadcrumbs.tsx
    │   │   │   └── useFileExplorer.ts
    │   │   ├── OnScreenKeyboard/      # מקלדת מגע וירטואלית
    │   │   │   ├── OnScreenKeyboard.tsx
    │   │   │   ├── KeyboardContext.tsx
    │   │   │   └── layouts.ts
    │   │   ├── PinPad/                # לוח מקשים נומרי מודאלי
    │   │   │   ├── PinPadModal.tsx
    │   │   │   └── usePinPad.ts
    │   │   ├── StatusBar/             # סרגל תחתון, שעון חי ותאריך עברי
    │   │   │   ├── StatusBar.tsx
    │   │   │   └── hebrewCalendar.ts  # המרה מדויקת לגימטריה
    │   │   ├── Dialog/                # מערכת דיאלוגים וטוסטים
    │   │   │   ├── DialogProvider.tsx
    │   │   │   └── ToastContainer.tsx
    │   │   └── Ornaments/             # רכיבי כתר תורני ועיטורי זהב (SVG)
    │   ├── styles/
    │   │   ├── theme.css              # משתני ה-Theme המקוריים
    │   │   └── global.css
    │   └── utils/
    │       ├── formatters.ts          # פורמט זמנים, משקלי קבצים, שמות
    │       └── hebrewSort.ts          # מיון עברי רגיש אותיות
    ├── kiosk/                         # אפליקציית הקיוסק
    │   ├── main.tsx                   # נקודת כניסה
    │   ├── KioskRoot.tsx              # שלד ומסגרת זהב חיצונית
    │   ├── store/
    │   │   ├── useKioskStore.ts       # ניהול State: כוננים, קבצים נבחרים, העתקה
    │   │   └── useInactivityTimer.ts  # טיימר 100 שניות + מודאל 20 שניות
    │   ├── views/
    │   │   ├── IdleView/              # מסך פתיחה + מודעות נגללות
    │   │   ├── MainView/              # חיפוש ראשי ו-2 כרטיסי פעולה
    │   │   ├── CopyView/              # טבלת שיעורים וסרגל העתקה תחתון
    │   │   └── RequestView/           # טופס הגשת שיעור מ-USB
    │   └── modals/
    │       ├── CopyProgressModal.tsx  # דיאלוג התקדמות העתקה
    │       ├── FloatingCopyWidget.tsx # ווידג'ט מזעור העתקה צף
    │       ├── DestChoiceModal.tsx    # בחירת תיקיית יעד ב-USB
    │       └── BlockedFolderModal.tsx # מודאל תיקייה חסומה
    └── admin/                         # אפליקציית הניהול
        ├── main.tsx                   # נקודת כניסה
        ├── AdminRoot.tsx              # סרגל צד + פאנל תוכן ראשי
        ├── store/
        │   └── useAdminStore.ts       # ניהול לשונית פעילה, בקשות, הגדרות
        ├── navigation/
        │   └── AdminSidebar.tsx
        ├── panes/
        │   ├── DashboardPane.tsx      # 4 כרטיסי KPI ובקשות אחרונות
        │   ├── FoldersPane.tsx        # סייר קבצים לניהול, שורש וסיסמאות
        │   ├── RequestsPane/          # טבלת בקשות ונגן שמע מעוגן
        │   │   ├── RequestsPane.tsx
        │   │   └── AudioPlayerDock.tsx
        │   ├── UploadPane.tsx         # Drag & Drop להעלאת שיעורים
        │   ├── SettingsPane/          # הגדרות שורש, אבטחה, מודעות ומיתוג
        │   └── LogsPane.tsx           # יומן אירועי מערכת
        └── modals/
            └── SetFolderPasswordModal.tsx
```

---

## 4. מודל הנתונים ושכבת ה-Type Safety (`bridgeTypes.ts`)

הגדרת Typescript קשיחה שתמנע באגים של שמות שדות (`camelCase` מול `PascalCase`):

```typescript
// כונני USB
export interface UsbDrive {
    driveLetter: string;
    volumeLabel: string;
    totalSizeBytes: number;
    totalFreeSpaceBytes: number;
    availableFreeSpaceBytes: number;
    displayName: string;
}

// קובץ שיעור
export interface LessonFile {
    fileName: string;
    relativePath: string;
    fullPath?: string;
    sizeBytes: number;
    duration?: string;
    formattedDuration?: string;
    lastModified?: string;
}

// צומת תיקייה בעץ
export interface FolderNode {
    name: string;
    relativePath: string;
    isProtected: boolean;
    subFolders: FolderNode[];
    files: LessonFile[];
    fileCount?: number;
}

// התקדמות העתקה (Push Event)
export interface CopyProgressEvent {
    jobId: string;
    currentFile: string;
    filesCopied: number;
    totalFiles: number;
    bytesCopied: number;
    totalBytes: number;
    percentage: number;
    speedBytesPerSecond: number;
    estimatedRemainingSeconds?: number;
}

// בקשת שיעור של תלמיד
export interface PendingLessonRequest {
    id: string;
    submittedAt: string;
    studentName: string;
    lessonName?: string;
    originalFileName: string;
    pendingFilePath: string;
    requestedTargetFolderPath: string;
    fileSizeBytes: number;
    note?: string;
    audioUrl?: string;
}
```

---

## 5. ארכיטקטורת ניהול ה-State

### א. Kiosk Store (`useKioskStore`)
* **תצוגה נוכחית:** `'idle' | 'main' | 'copy' | 'request'`
* **כונני USB:** מערך כוננים מחוברים + כונן יעד נבחר.
* **בחירת קבצים ותיקיות:**
  * `selectedFiles: Map<string, SelectedFileItem>`
  * `selectedFolders: Map<string, FolderNode>`
  * חישוב אוטומטי של סך הבתים לבחירה ובדיקת חריגה מנפח ה-USB.
* **ניהול העתקות (Background Copy):**
  * `isCopying: boolean`
  * `activeJobId: string | null`
  * `isProgressModalMinimized: boolean`
  * `copyProgress: CopyProgressEvent | null`
  * תמיכה ב-`appendCopy` כאשר התלמיד מוסיף קבצים תוך כדי ריצת משימה.
* **אבטחה וסשן:**
  * `unlockedFolders: Set<string>`
  * `supervisorPin: string | null`
* **איפוס מלא (`resetKioskSession`):**
  * מופעל בעת ניתוק כונן, יציאה מנווטת או הפעלת טיימר חוסר פעילות.

### ב. Admin Store (`useAdminStore`)
* **לשונית פעילה:** `'dashboard' | 'folders' | 'requests' | 'upload' | 'settings' | 'logs'`
* **נגן אודיו:** קובץ פעיל, מצב ניגון, מהירות (1.0x - 2.0x), עוצמת שמע, Scrubber.
* **קונפיגורציית עמדה:** שורש שיעורים, מדיניות חסימה, הודעת מערכת פתיחה.

---

## 6. טבלת מיפוי והחלפה (Current Vanilla -> Proposed React)

| קוד קיים ב-Vanilla JS | קומפוננטת React המוצעת | אחריות עיקרית |
| :--- | :--- | :--- |
| [`ui/shared/bridge.js`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/bridge.js) | `src/bridge/WebBridgeClient.ts` | תקשורת Promise + Event Emitter מול WebView2 / Mock. |
| [`ui/shared/status-bar.js`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/status-bar.js) | `src/shared/components/StatusBar/` | שעון חי, לוח שנה עברי באותיות, סטטוס מערכת. |
| [`ui/shared/components/file-explorer/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/components/file-explorer/) | `src/shared/components/FileExplorer/` | סייר עץ + טבלה ריאקטיבי, סינון, מיון ובחירה. |
| [`ui/shared/components/on-screen-keyboard/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/components/on-screen-keyboard/) | `src/shared/components/OnScreenKeyboard/` | מקלדת מגע בעברית/אנגלית/מספרים עם עוגן תחתון. |
| [`ui/shared/components/pin-pad/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/components/pin-pad/) | `src/shared/components/PinPad/PinPadModal.tsx` | דיאלוג קוד מנהל ואחראי נומרי. |
| [`ui/shared/components/dialog/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/components/dialog/) | `src/shared/components/Dialog/` | Alert, Confirm, Toast מעוצבים כ-React Hooks (`useDialog`). |
| [`ui/kiosk/kiosk-announcements.js`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/kiosk/kiosk-announcements.js) | `src/kiosk/views/IdleView/AnnouncementTicker.tsx` | גלילת הודעות מערכת חלקה ב-Loop ללא קפיצות. |
| [`ui/kiosk/kiosk-search.js`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/kiosk/kiosk-search.js) | `src/kiosk/views/MainView/KioskSearchBar.tsx` | חיפוש מ-4 תווים ומעלה עם תוצאות ישירות. |
| [`ui/kiosk/kiosk-copy.js`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/kiosk/kiosk-copy.js) | `src/kiosk/views/CopyView/` + Modals | ניהול העתקות, מודאל פרוגרס, ווידג'ט צף. |
| [`ui/admin/admin-requests.js`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/admin/admin-requests.js) | `src/admin/panes/RequestsPane/` | טבלת אישור בקשות ונגן שמע מעוגן עם גלי קול. |
| [`ui/admin/admin-settings.js`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/admin/admin-settings.js) | `src/admin/panes/SettingsPane/` | עריכת קונפיגורציה, מיתוג ויומן Audit Logs. |

---

## 7. תוכנית ביצוע מדורגת (Implementation Phases)

1. **שלב 1: תשתית וסביבת פיתוח**
   * אתחול פרויקט Vite עם TypeScript תחת `src-ui/`.
   * הגדרת `vite.config.ts` להפקת `kiosk/index.html` ו-`admin/index.html` ישירות ל-`ui/`.
   * העברת משתני העיצוב מ-[`theme.css`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/shared/theme.css) והנכסים הגרפיים (`assets/`).
   * הטמעת `WebBridgeClient.ts` עם מוק דפדפן מלא לפיתוח עצמאי מהיר.
2. **שלב 2: ספריות וקומפוננטות הליבה המשותפות**
   * פיתוח `StatusBar` (כולל אלגוריתם הגימטריה העברית).
   * פיתוח `OnScreenKeyboard` (מעגן תחתון ומערכי מקשים).
   * פיתוח `PinPadModal` ו-`DialogProvider`.
   * פיתוח `FileExplorer` גמיש (עץ + טבלה + מיון עברי + מניעת Race Conditions).
3. **שלב 3: בניית אפליקציית הקיוסק (Kiosk)**
   * מסך פתיחה (`IdleView`) ומודעות מערכת נגללות.
   * מסך ראשי (`MainView`) וחיפוש.
   * סייר העתקת שיעורים (`CopyView`), חישוב מקום ב-USB והפעלת העתקה.
   * מודאל התקדמות העתקה, מזעור לווידג'ט צף ותמיכה ב-`appendCopy`.
   * טופס בקשת שיעור (`RequestView`) וטיימר חוסר פעילות.
4. **שלב 4: בניית אפליקציית הניהול (Admin)**
   * סרגל צד ולוח בקרה (`DashboardPane`).
   * ניהול תיקיות, שורש מערכת והגנת סיסמאות (`FoldersPane`).
   * בקשות ממתינות ונגן אודיו מעוצב (`RequestsPane`).
   * העלאת שיעורים (`UploadPane`), הגדרות מיתוג ואבטחה (`SettingsPane`), ויומן מערכת (`LogsPane`).
5. **שלב 5: בדיקות אינטגרציה ואימות**
   * בדיקת Build ויצירת הקבצים המדויקים.
   * אימות הפעלה בתוך מעטפת WPF / WebView2 (ללא שגיאות Lockdown).
   * הרצת `dotnet test` לוודא תקינות מלאה של ה-WebBridge וה-Backend.
