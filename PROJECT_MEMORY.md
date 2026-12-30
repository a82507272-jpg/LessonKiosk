# PROJECT MEMORY - Shma'ata (LessonKiosk)

_תאריך עדכון אחרון: 26 באוקטובר 2026_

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
  - `Ctrl + Shift + A` או `Ctrl + Alt + Shift + X`: פתיחת דיאלוג הזנת קוד מנהל (`PinPadModal`) במסך הפתיחה ובמסך הראשי. נתמך הן ב-Win32 Hook, הן ברמת WPF WebView2, והן ברמת ה-DOM ב-React.
  - `Ctrl + Alt + Shift + F12`: יציאת חירום נייטיבית לתחזוקת Windows (`EmergencyExitDialog.cs`) - נתמך ב-Hook, ב-WPF ודרך WebBridge (`openEmergencyExit`).
  - `Ctrl + Shift + D`: החלפת מצב זיהוי כוננים פנימיים (מצב פיתוח).
  - **כניסת מנהל במגע/עכבר (Touch Kiosk):**
    - 5 הקשות רצופות תוך 2.5 שניות על סמל "שמעתא" (במסך הפתיחה או במסך הראשי).
    - אזורי לחיצה נסתרים בפינות העליונות (ימין ושמאל, 80x80 פיקסלים) ללא חסימת `pointer-events`.

## 3. החלטות טכניות ומוסכמות מחייבות
- **איסור מוחלט על סריקת תיקיות בת (Zero Subfolder Recursion):** הסייר טוען אך ורק את הרמה הישירה של התיקייה הפתוחה (`RecurseSubdirectories = false`). גודל תיקייה מוצג כ-`--` קבוע ללא שום סריקה רקורסיבית מוקדמת, להבטחת מהירות מקסימלית ומניעת תקיעות על מאגרי ענק.
- **מוסכמת ניווט בסייר:** לחיצה על שורת תיקייה מנווטת לתוכה; סימון להעתקה מבוצע אך ורק באמצעות הצ'קבוקס.
- **מיון עברי:** כל המיונים ב-UI מתבצעים באמצעות `localeCompare('he')`.
- **מנוע העתקה אחיד (Unified Copy Engine):** `FileCopyService` משרת הן העתקה מהמאגר ל-USB והן העלאת שיעור מה-USB למאגר (סיומת זמנית `.partial`, דיווח התקדמות כל 80ms, חלון מהירות נע של 3.5 שניות ב-`RollingSpeedTracker`).
- **שמירת מבנה בהעתקה:** קובץ בודד מועתק לתת-תיקייה ב-USB לפי שם תיקיית האב הישירה שלו (`$Subfolder/$File`) **אך ורק** כאשר היעד הוא תיקיית ברירת המחדל (תיקיית השורש המנוהלת ב-USB, כגון "שיעורים שהועתקו"). כאשר המשתמש בוחר תיקיית יעד מותאמת אישית (Custom Destination Folder), קבצים בודדים מועתקים ישירות לתוכה ללא יצירת תיקיית אב, בעוד שתיקיות שלמות ממשיכות לשמר את שמן ואת מבנה תתי-התיקיות שלהן.
- **מקלדת וירטואלית ודיאלוגים:** מקלדת מגע בעוגן תחתון (`z-index: 9000`), מודאלים צפים מעל (`z-index: 10000`). החרגת פסי גלילה/שמע (`input[type=range]`) ממאזין הפוקוס של המקלדת.
- **טיימר אי-פעילות:** 100 שניות + מודאל אזהרה 20 שניות לאיפוס סשן בין משתמשים (מושהה אוטומטית בזמן העתקה או העלאה פעילה).

## 4. מלכודות ידועות ותקלות שטופלו
- **לכידת מקשים ב-WebView2:** פקד WebView2 בולע צירופי מקשים של Win32 כאשר הוא מקבל פוקוס. הותקנו מאזינים ב-3 שכבות שונות: Win32 Low-Level Hook ב-`InputGuard`, אירוע `KeyDown` ב-WPF `WebViewHost`, ומאזין גלובלי של `window.addEventListener('keydown')` ב-React. בנוסף, `InputGuard.InstallHooks()` מותקן כעת תמיד (גם במצב פיתוח, תוך שמירה על `BlockDangerousKeys = false` בפיתוח).
- **חסימת לחיצה על טריגר מנהל:** `#admin-secret-trigger` הכיל `pointer-events-none` וגודל של `1x1` פיקסלים; תוקן לאזור פעיל של `20x20` (80px) עם שקיפות מלאה בפינות, לצד הוספת זיהוי 5 הקשות על סמל המערכת.
- **סמלים וגרפיקה (Emblems):** שלושת הסמלים (`crest.png`, `ateret-shlomo-crest.png`, `zichron-yehuda-crest.png`) הופקו מחדש בהתאמה מושלמת לפלטת הצבעים החדשה (כחול ספיר `#2563EB`, זהב עשיר, רקע שקוף נקי).
- **מטמון WebView2 ונתיב סמל ישן (Assets Caching & Legacy LogoPath):** פקד WebView2 שמר במטמון הדיסק הפנימי (`Cache_Data`) קובצי תמונה מה-Virtual Host ומנע הצגת תמונות חדשות שהוחלפו בדיסק. הוגדר `--disable-http-cache` ונוסף `ClearBrowsingDataAsync` באתחול. כמו כן, נתיב הסמל הישן (`../shared/assets/crest.png`) נורמל ל-`/assets/crest.png` ב-C# וב-React (`resolveLogoPath`), ונוקו שאריות תיקיית `shared` הישנה.
- **הסרת ממשק ה-Legacy הישן (Removal of ui-legacy):** תיקיית `ui-legacy` הוסרה לחלוטין מהמאגר. בדיקות C# שכללו Fallback לנתיב הישן (`HardeningResilienceTests.cs` עבור `app.ico` ו-`UsbDetectionAndUiSwitchTests.cs` עבור `kiosk.js`) עודכנו לפנות ישירות ל-`ui/public/assets/` ולהסתמך על בדיקות ה-C# וה-Vitest העדכניות, ללא שום תלות בקוד הישן.
- **Obfuscar בסקריפט ה-Release:** הכלי אינו מותקן כברירת מחדל בסביבה; [`deploy/build-release.ps1`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/deploy/build-release.ps1) בודק קיום ומדלג עליו בצורה שקופה מבלי לקרוס.
- **הפרדת נכסי UI באריזה:** `LessonKiosk.App.csproj` וסקריפט הבנייה מעתיקים אך ורק את `ui/dist` (ולא את תיקיית המקור) כדי למנוע זליגת `node_modules` לתוצרי ההפצה.
- **Virtual Host ב-WebView2:** מיפוי `https://ui.kiosk/` ב-[`WebViewHost.cs`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/src/LessonKiosk.Presentation/WebViewHost.cs) הכרחי לטעינת ES Modules תקנית בכרום.

## 5. פקודות עבודה ובנייה
- **פיתוח UI:** `cd ui` ואז `npm run dev` (כולל Mock מלא של 38 הפקודות בדפדפן).
- **בדיקות UI:** `cd ui` ואז `npm test -- --run` (Vitest, 114 בדיקות).
- **בניית UI:** `cd ui` ואז `npm run build` (הפקה ל-`ui/dist`).
- **קומפילציית Backend:** `dotnet build` (או `dotnet build -c Release -r win-x64`).
- **בדיקות Backend:** `dotnet test --no-build --filter "FullyQualifiedName!~Ui"` (124 בדיקות ליבה).
- **אריזת Release:** `powershell -ExecutionPolicy Bypass -File deploy/build-release.ps1` (מבוצע **אך ורק** על פי בקשה מפורשת מהמשתמש!).

## 6. סטטוס נוכחי והשלבים הבאים
- **בדיקות:** 248 בדיקות אוטומטיות עוברות בהצלחה מלאה (114 Frontend ב-Vitest + 134 Backend ב-dotnet test).
- **מפת ביקורת ארכיטקטורה (6 מודולים - docs/system_architecture_audit_modules.md):**
  - **Batch 1 (React Frontend: Kiosk, Admin, Components, Stores) - הושלם בהצלחה מלאה!**
  - **Batch 2 (WebBridge & IPC Protocol Contract) - הושלם בהצלחה מלאה!**
    1. **מניעת פסק זמן שגוי בדיאלוגים:** הוספת `'pickFolder'` ו-`'pickAnnouncementFile'` ל-`LONG_TIMEOUT_ACTIONS` (180 שניות) ב-[`WebBridgeClient.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/bridge/WebBridgeClient.ts).
    2. **מניעת זליגת זיכרון וטיימרים ב-IPC:** עטיפת `window.chrome.webview.postMessage` ב-`try/catch` פנימי ב-[`WebBridgeClient.ts`](file:///c:/Users/temporary/Desktop/shma'ata/ui/src/bridge/WebBridgeClient.ts).
    3. **מניעת דריסת הגדרות ב-updateConfig:** מיזוג תצורה חלקי מעל הקיים ב-[`AdminAndSystemCommands.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebBridge/Commands/AdminAndSystemCommands.cs).
    4. **אימות גבולות כונן ב-submitRequest:** הזרקת `IUsbWatcherService` ו-`AdminExitGate` ל-[`SubmitRequestCommand.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebBridge/Commands/RequestCommands.cs) עם אימות שהקובץ המוגש שוכן בכונן USB חיצוני מחובר (תוך החרגת מצב מנהל ומצב פיתוח).
    5. **הגבלת גודל קובץ מודעה:** בדיקת סף גודל ב-[`AnnouncementCommands.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebBridge/Commands/AnnouncementCommands.cs) (עד 10MB לתמונות ו-5MB למסמכים/טקסט) למניעת עומס זיכרון וניפוח `config.json`.
    6. **בדיקות רגרסיה ושלמות מקיפות:** בדיקות יחידה ב-[`WebBridgeTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/WebBridgeTests.cs) לווידוא אי-כפילות של כל 38 הפקודות ב-DI, חסימה הרמטית של כל 15 פקודות ה-Admin במצב קיוסק, אימות גבולות USB ב-`submitRequest`, ובדיקת חסימת קובצי מודעה חורגים.
  - **Batch 3 (Core File Engine & Storage Management) - הושלם בהצלחה מלאה!**
    1. **אבטחת גבולות וקוד מת (קבוצה 1):** תיקון `ValidatePathBoundary` לסגירת עקיפת קידומת שם ומחיקת 22 שורות מתות (`CountAudioFilesFast`).
    2. **נעילות יעד וכפילויות (קבוצה 2):** שחרור נעילה ישנה ורכישת נעילה על קובץ חלופי ב-`KeepBoth`, הזרקת `IDestinationLockRegistry` ל-`DuplicateDetectionService` והתחשבות בנעילות פעילות ב-`GenerateUniqueFilePath` למניעת התנגשויות בעבודות מקביליות, נעילת יעד בלעדית, בדיקת שטח וניהול שחרור מקום ב-`CopySingleFileAsync`.
    3. **ביצועים ומקביליות זיכרון (קבוצה 3):** הוספת `GetRemainingPendingBytes()` ב-`CopyJob` לסיכום ישיר ב-Ledger ללא הקצאת O(N) רשימות בכל קובץ, יציאה מיידית (`break`) עם סימון יתר הפריטים בלולאת ביטול, וסנכרון קריאת הפריט האחרון תחת `lock (job.SyncRoot)`.
  - **Batch 4 (OS Services & Security) - הושלם בהצלחה מלאה (כל 4 הקבוצות)!**
    1. **הגנת מניפולציית שעון מערכת (קבוצה 1):** זיהוי `DateTimeOffset.UtcNow < firstRun` ב-`LicenseService` המפקיע מיידית את תקופת הניסיון (`TrialExpired`, 0 ימים נותרים), והגבלת ימי הניסיון הנותרים לתקרה של `TrialDays`.
    2. **כתיבה אטומית ווידוא תיקייה (קבוצה 1):** יצירת תיקיית התצורה במידת הצורך וכתיבת `trial.json` דרך קובץ זמני `.tmp` והחלפה אטומית (`File.Move` עם `overwrite: true`) למניעת השחתת קובץ בעת כיבוי פתאומי.
    3. **יציבות מזהה מכונה באופליין (קבוצה 1):** הסרת התלות ב-`NetEnabled=True` ב-`MachineIdService` כדי למנוע את שינוי ה-`MachineId` ופסילת רישיונות בעמדות לא-מחוברות בעת חיבור כבל רשת, לצד מיון דטרמיניסטי של כתובות ה-MAC של מתאמים פיזיים.
    4. **אבטחת סיסמאות ומקביליות (קבוצה 2):**
       - סנכרון מלא של קריאות `_passwordHashes` ב-[`FolderPasswordService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/FolderPasswordService.cs) באמצעות `_lock` ב-`IsFolderProtectedAsync` וב-`VerifyPasswordAsync` (חישוב ה-PBKDF2 מתבצע מחוץ לנעילה למניעת תקיעת Threads).
       - תיקון `NormalizePath` ב-`FolderPasswordService` לבדיקת מפריד נתיב תקני (`root + "\\"` / `root + "/"`) למניעת חיתוך שגוי של תיקיות אחיות עם קידומת זהה (כגון `C:\Lessons_Archive`).
       - הוספת מנגנון קובץ גיבוי `.bak` ושחזור אוטומטי מקובץ פגום ב-[`AdminPasswordService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/AdminPasswordService.cs), לצד אתחול בטוח לברירת מחדל בעת השחתה כפולה למניעת השבתת העמדה.
    5. **ניטור חומרה וזיהוי כונני USB (קבוצה 3 - ממצאים 10 ו-12):**
       - **מניעת הצפת יומן שגיאות (Deduplication / Throttling):** הוספת מעקב `_lastScanErrors` לפי אות כונן ב-[`UsbWatcherService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/UsbWatcherService.cs). שגיאה מדווחת פעם אחת בלבד כל עוד הודעת השגיאה זהה, ומדווחת מחדש רק בשינוי הודעת השגיאה או לאחר שהכונן התאושש והתקלקל שוב (נחסכו 2,400 רשומות שווא בשעה).
       - **החרגת כונני גיבוי דרך `config.json`:** הוספת מאפיין `ExcludedDrives` ב-[`AppDesignConfig.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Models/AppDesignConfig.cs) (ברירת מחדל: `["I:\\", "W:\\"]`), חשיפת מאפיין ב-[`IUsbWatcherService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/IUsbWatcherService.cs), ונרמול אותיות כונן אוטומטי.
    6. **תור בקשות, יומן ומסמכים (קבוצה 4 - ממצאים 2, 3, 11, 13):**
       - **ניקוי קובץ יתום בהגשת בקשה:** עטיפת פעולת ההעתקה ב-`try/catch` ב-[`RequestQueueService.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/RequestQueueService.cs) ומחיקת קובץ ה-Pending הזמני במקרה של שגיאה או ביטול (ביטול דליפת קבצי זבל בדיסק).
       - **אישור בקשות עמיד וגיבוי מטא-דאטה:** בדיקה ב-`ApproveRequestAsync` האם הקובץ כבר הועבר בהצלחה ליעד הסופי בריצה קודמת שקרסה לפני עדכון המטא-דאטה והשלמת האישור ללא שגיאה, לצד שמירת עותק גיבוי `.bak` של `requests.json` ושחזור אוטומטי במקרה של קובץ ראשי פגום.
       - **אופטימיזציית יומן ב-GetLogsAsync:** קריאה הפוכה (מהקובץ והשורה החדשים ביותר) ועצירה מוקדמת (`break`) ברגע שנאספו `skip + limit` רשומות או שהגענו לרשומה שמוקדמת מ-`from`, החוסכת טעינה ופענוח JSON של כל ההיסטוריה לזיכרון.
       - **פענוח ביטול הדגשה וסגנון ב-DOCX:** הוספת `IsFormattingActive` ב-[`DocxAnnouncementReader.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Core/Services/DocxAnnouncementReader.cs) הבודק מאפייני `w:val` ומזהה נכונה ערכי `0`, `false` ו-`off` עבור הדגשה, נטייה וקו תחתון.
    7. **כיסוי בדיקות יחידה מלא:** בדיקות מקיפות ב-[`LicenseServiceTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/LicenseServiceTests.cs), [`ConfigAndUsbTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/ConfigAndUsbTests.cs), [`RequestQueueAndLogTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/RequestQueueAndLogTests.cs) ו-[`DocxAnnouncementReaderTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/DocxAnnouncementReaderTests.cs).
  - **Batch 5 (Host Shell & Enforcement) - הושלם בהצלחה מלאה (כל 4 הקבוצות, 14 מתוך 14 ממצאים)!**
    1. **מניעת כפילות Hooks ב-Win32 (קבוצה 1):** הוספת תמיכה בהזרקת `InputGuard` מוזרק ב-`LockdownProviderFactory.CreateProvider(configPath, inputGuard)` וחיבורו ב-`AppBootstrapper.cs` כך ש-`Win32LockdownProvider` ו-`ShellLauncherLockdownProvider` משתמשים במופע ה-Singleton של ה-DI במקום להקצות מופע נפרד ומתחרה.
    2. **סגירת חורי בריחה במקלדת (קבוצה 1):** הוספת חסימת `Alt+Space` ב-`InputGuard` (בליעת פתיחת תפריט חלון מערכת של Windows), וחסימת כל מקש שנלחץ כאשר מקש Windows מוחזק לחוץ (`IsKeyPressed(VK_LWIN) || IsKeyPressed(VK_RWIN)`).
    3. **אבטחת קבלת Module Handle (קבוצה 1):** מעבר ל-`GetModuleHandle(null)` במקום פתיחת `Process.GetCurrentProcess().MainModule`, המונע פתיחת Handle תהליך וחריגות הרשאה אפשריות.
    4. **כיסוי בדיקות יחידה מלא למקלדת (קבוצה 1):** חילוץ `HandleKeyDown` ב-`InputGuard` עם delegate מצב מקשים הניתן לבדיקה טהורה, והוספת 8 בדיקות מקיפות ב-`EnforcementTests.cs`.
    5. **מניעת גניבת פוקוס ב-OnDeactivated (קבוצה 2):** הוספת בדיקה ב-`MainWindow.xaml.cs` שלא להחזיר פוקוס בכוח כאשר `EmergencyExitDialog` פתוח או כאשר חלון בן כלשהו גלוי (`OwnedWindows.Any(w => w.IsVisible)`), ובכך למנוע נעילת דיאלוגים מודאליים ומניעת הזנת סיסמה.
    6. **מנעול Re-entrancy לחלונית חירום (קבוצה 2):** הוספת `_currentEmergencyDialog` ב-`MainWindow.xaml.cs` שמחזיר לפוקוס את החלונית הקיימת (`Activate()`) אם היא כבר פתוחה ובולע קריאות כפולות.
    7. **ביטול דלת אחורית "1234" (קבוצה 2):** הפיכת `IAdminPasswordService` לחובה בבנאי `MainWindow` (עם `ArgumentNullException` ו-`GetRequiredService` ב-`AppBootstrapper.cs`) והסרת סיסמת ה-Fallback החרצובה.
    8. **ליטוש XAML ומימוש IDisposable (קבוצה 2):** תיקון שגיאת הכתיב בכותרת החלון (`Title="שמעתא"` במקום "שמעתתא") ומימוש מלא של `IDisposable` ב-`MainWindow` לניקוי דטרמיניסטי של `_webViewHost` ו-`_deviceNotifyHandle`.
    9. **הידוק אבטחת Whitelist כתובות (קבוצה 3):** החלפת הבדיקה המחרוזתית הרופפת ב-[`WebViewHost.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Presentation/WebViewHost.cs) בשיטת ניתוח `Uri` קשיחה (`ClassifyNavigation`): חסימת כל דומיין חיצוני, פרוטוקול HTTP או קבצים מקומיים, והתרת סכמות `about:`/`data:` ו-`https://ui.kiosk/` עבור `/kiosk` ו-`/admin` בלבד.
    10. **התאוששות חכמה מקריסת דפדפן (קבוצה 3):** הבחנה ב-`OnProcessFailed` באמצעות `DetermineRecoveryAction`: קריסות Renderer/GPU מפעילות `Reload()` מקומי, בעוד קריסת תהליך הדפדפן הראשי (`BrowserProcessExited`) מפעילה אתחול מחדש של האפליקציה ויציאה מסודרת להפעלה מחדש ע"י ה-Watchdog למניעת תקיעה על מסך שחור.
    11. **כיסוי בדיקות יחידה מקיף (קבוצה 3):** הוספת 28 בדיקות יחידה ב-[`WebViewHostTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/WebViewHostTests.cs) המכסות חסימת כתובות חיצוניות וזדוניות, אישור ניווט פנימי מורשה, והתנהגות התאוששות מדויקת לפי סוג הקריסה ומספר הניסיונות.
    12. **ברירת מחדל חכמה לספק נעילה (קבוצה 4 - ממצא 11):** ב-[`LockdownProviderFactory.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Enforcement/LockdownProviderFactory.cs), אם לא הוגדר ספק ב-`enforcement.json`, בדיקה אוטומטית האם `explorer.exe` פעיל (`CheckIfExplorerRunning` עם אפשרות הזרקת Delegate לבדיקות). אם כן, ברירת המחדל היא `Win32LockdownProvider` (הסתרת שורת משימות והפעלת Watchdog); אם אינו פעיל (Shell אמיתי), נבחר `ShellLauncherLockdownProvider`.
    13. **מניעת נעילה קבועה של מנהל המשימות (קבוצה 4 - ממצא 12):** ב-[`SystemPolicyGuard.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Enforcement/SystemPolicyGuard.cs), בעת `RestorePolicies()` ביציאת מנהל לתחזוקה, ערכי הגבלת כלי מערכת (`DisableTaskMgr`, `DisableLockWorkstation`, `DisableChangePassword`) נמחקים/מאופסים ל-0 תמיד, כך שגם אם העמדה נסגרה בכפייה/הפסקת חשמל בסבב קודם והערך שגובה באתחול היה 1, המנהל מקבל גישה מלאה.
    14. **עמידות טיימר תחזוקה לילי (קבוצה 4 - ממצא 13):** ב-[`App.xaml.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.App/App.xaml.cs), מעבר לבדיקה כל 20 דקות בחלון שעות (04:00 עד 06:00 בבוקר), ועדכון `_lastMaintenanceDay = now.Day` אך ורק בסיום מוצלח של פעולות הניקוי, כך שאם הייתה העתקה פעילה בשעה 04:00 הניקוי יבוצע ברגע שהיא מסתיימת.
    15. **הסתרת שורות משימות בריבוי מסכים (קבוצה 4 - ממצא 14):** ב-[`TaskbarController.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Enforcement/TaskbarController.cs), שימוש ב-`FindWindowEx` בלולאת `ToggleSecondaryTaskbars` להסתרה והצגה הרמטית של כלל חלונות `Shell_SecondaryTrayWnd` בכל הצגים המשניים (מעבר למסך השני).
    16. **כיסוי בדיקות יחידה נוסף (קבוצה 4):** הוספת בדיקות ב-[`EnforcementTests.cs`](file:///c:/Users/temporary/Desktop/shma'ata/src/LessonKiosk.Tests/EnforcementTests.cs) לווידוא איפוס ומחיקת מדיניות מנהל משימות ברג'יסטרי גם בעת קריסה מוקדמת, בחירת ספק לפי פעילות Explorer, ובדיקת לולאת ריבוי מסכים ב-TaskbarController.
- **השלבים הבאים (Next Steps):**
  - ביצוע **Batch 6** (תהליך פיקוח חיצוני: `LessonKiosk.Watchdog`).
- **קומפילציה ובדיקות:** `dotnet build` נקי לחלוטין (0 Warnings, 0 Errors), כל 201 בדיקות ה-Backend ב-`dotnet test` ו-114 בדיקות ה-Frontend ב-Vitest (סה"כ 315 בדיקות) עוברות בהצלחה מלאה.



