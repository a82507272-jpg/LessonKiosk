# PROJECT MEMORY - Shma'ata (LessonKiosk)

_תאריך עדכון אחרון: 19 באוקטובר 2026_

## 1. מטרת הפרויקט
עמדת קיוסק עצמאית ומאובטחת ("שמעתא") להעתקת שיעורי שמע והרצאות להתקני USB חיצוניים, עם ממשק מגע ידידותי, בקרת הרשאות, אפשרות להגשת שיעורים חדשים וארגון תכנים ב-USB.

## 2. ארכיטקטורה ומיקומי קבצים מרכזיים
- **מעטפת ו-Host:** אפליקציית WPF / .NET 8 המארחת WebView2 ([`src/LessonKiosk.App`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.App), [`src/LessonKiosk.Presentation`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Presentation)).
- **שכבת ליבה (Backend):** שירותי מערכת ב-[`src/LessonKiosk.Core`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Core) (`FolderTreeService`, `FileCopyService`, `UsbWatcherService`, ניהול סיסמאות וקונפיגורציה).
- **תהליך פיקוח (Watchdog):** תהליך עצמאי המפקח על פעילות הקיוסק ב-[`src/LessonKiosk.Watchdog`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Watchdog).
- **בקרת נעילה (Enforcement):** חסימות מקלדת וסביבת Windows ב-[`src/LessonKiosk.Enforcement`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Enforcement) (`InputGuard`).
- **פרוטוקול תקשורת (WebBridge):**
  - Backend: נתב פקודות ואירועי Push מול ה-WebView ב-[`src/LessonKiosk.Presentation/WebBridge/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Presentation/WebBridge/).
  - Frontend: קליינט תקשורת וטיפוסי TypeScript מלאים (37 פקודות + 11 אירועים) ב-[`ui/src/bridge/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui/src/bridge/).
- **ממשק משתמש (React UI):**
  - מבוסס **Vite 6 + React 19 + TypeScript + Tailwind CSS** ב-[`ui/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/ui).
  - מבנה MPA (Multi-Page Application) עם שני עמודי כניסה עצמאיים: `kiosk/index.html` (עמדת התלמיד) ו-`admin/index.html` (ממשק הניהול).
  - ערכת נושא: Light Slate (`#F8FAFC`, הדגשת Sapphire Blue `#2563EB`, גופן `Heebo` אופליין מלא).
- **קיצורי דרך ומעברי חירום:**
  - `Ctrl + Alt + Shift + X`: פתיחת דיאלוג הזנת קוד מנהל (`PinPadModal`) במסך הפתיחה.
  - `Ctrl + Alt + Shift + F12`: יציאת חירום נייטיבית לתחזוקת Windows (`EmergencyExitDialog.cs`).

## 3. החלטות טכניות ומוסכמות מחייבות
- **איסור מוחלט על סריקת תיקיות בת (Zero Subfolder Recursion):** הסייר טוען אך ורק את הרמה הישירה של התיקייה הפתוחה (`RecurseSubdirectories = false`). גודל תיקייה מוצג כ-`--` קבוע ללא שום סריקה רקורסיבית מוקדמת, להבטחת מהירות מקסימלית ומניעת תקיעות על מאגרי ענק.
- **מוסכמת ניווט בסייר:** לחיצה על שורת תיקייה מנווטת לתוכה; סימון להעתקה מבוצע אך ורק באמצעות הצ'קבוקס.
- **מיון עברי:** כל המיונים ב-UI מתבצעים באמצעות `localeCompare('he')`.
- **מנוע העתקה אחיד (Unified Copy Engine):** `FileCopyService` משרת הן העתקה מהמאגר ל-USB והן העלאת שיעור מה-USB למאגר (סיומת זמנית `.partial`, דיווח התקדמות כל 80ms, חלון מהירות נע של 3.5 שניות ב-`RollingSpeedTracker`).
- **שמירת מבנה בהעתקה:** קובץ בודד מועתק לתת-תיקייה ב-USB לפי שם תיקיית האב הישירה שלו (`$Subfolder/$File`).
- **מקלדת וירטואלית ודיאלוגים:** מקלדת מגע בעוגן תחתון (`z-index: 9000`), מודאלים צפים מעל (`z-index: 10000`). החרגת פסי גלילה/שמע (`input[type=range]`) ממאזין הפוקוס של המקלדת.
- **טיימר אי-פעילות:** 100 שניות + מודאל אזהרה 20 שניות לאיפוס סשן בין משתמשים (מושהה אוטומטית בזמן העתקה או העלאה פעילה).

## 4. מלכודות ידועות ותקלות שטופלו
- **Obfuscar בסקריפט ה-Release:** הכלי אינו מותקן כברירת מחדל בסביבה; [`deploy/build-release.ps1`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/deploy/build-release.ps1) בודק קיום ומדלג עליו בצורה שקופה מבלי לקרוס.
- **הפרדת נכסי UI באריזה:** `LessonKiosk.App.csproj` וסקריפט הבנייה מעתיקים אך ורק את `ui/dist` (ולא את תיקיית המקור) כדי למנוע זליגת `node_modules` לתוצרי ההפצה.
- **Virtual Host ב-WebView2:** מיפוי `https://ui.kiosk/` ב-[`WebViewHost.cs`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Presentation/WebViewHost.cs) הכרחי לטעינת ES Modules תקנית בכרום.
- **רספונסיביות במסכים צרים (<640px):** סרגל הפעולות ב-`CopyView` מתפצל ל-2 שורות כדי למנוע חפיפה בין כפתורי הפעולה לנתוני הבחירה; שורת הסטטוס מתמצתת את תוויות הכוננים.

## 5. פקודות עבודה ובנייה
- **פיתוח UI:** `cd ui` ואז `npm run dev` (כולל Mock מלא של 37 הפקודות בדפדפן).
- **בדיקות UI:** `cd ui` ואז `npm test -- --run` (Vitest, 88 בדיקות).
- **בניית UI:** `cd ui` ואז `npm run build` (הפקה ל-`ui/dist`).
- **קומפילציית Backend:** `dotnet build` (או `dotnet build -c Release -r win-x64`).
- **בדיקות Backend:** `dotnet test --filter "Category!=UI"` (135 בדיקות).
- **אריזת Release:** `powershell -ExecutionPolicy Bypass -File deploy/build-release.ps1` (מבוצע **אך ורק** על פי בקשה מפורשת מהמשתמש!).

## 6. סטטוס נוכחי והשלבים הבאים
- **בדיקות:** 223 בדיקות אוטומטיות עוברות בהצלחה מלאה (88 Frontend + 135 Backend).
- **שדרוג רספונסיביות:** הושלם עבור כל מסכי הקיוסק והניהול.
- **חבילת Release:** נבנתה ואומתה בהצלחה ב-[`publish/`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/publish) (`LessonKiosk.App.exe` + `LessonKiosk.Watchdog.exe` כ-Single File).
- **השלב הבא:** בדיקות ידניות על עמדת הקיוסק בפועל ע"י המשתמש.
