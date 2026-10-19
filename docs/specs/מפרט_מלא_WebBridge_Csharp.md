# מפרט טכני מלא ומחייב: שכבת ה-WebBridge (C# ↔ React/JS)

מסמך זה מהווה את **מקור האמת הבלעדי והמלא (Single Source of Truth)** לכל ממשקי התקשורת, הפקודות, האירועים ומודלי הנתונים בין מעטפת ה-Backend ב-C# (.NET 8 / WebView2) לבין ממשק המשתמש החדש ב-React.

כל השמות, השדות, הטיפוסים וסגנון האותיות (Casing) במסמך זה אומתו ישירות מול קוד המקור של ה-Backend.

---

## ⚡ ניווט מהיר ואינדקס (Quick Navigation)

### ראשי פרקים
* [1. ארכיטקטורת הפרוטוקול וכללי סיריאליזציה](#1-ארכיטקטורת-הפרוטוקול-וכללי-סיריאליזציה)
* [2. מבנה הודעות הפרוטוקול (Envelopes)](#2-מבנה-הודעות-הפרוטוקול)
* [3. אינדקס אירועי Push יזומים מ-C# (11 אירועים)](#3-קטלוג-אירועי-ה-push-11-אירועים)
* [4. טבלת אינדקס מרוכזת ל-37 הפקודות (Commands Cheat Sheet)](#טבלת-אינדקס-מהירה-37-פקודות)
* [5. קטלוג הפקודות המפורט](#4-קטלוג-37-הפקודות-commands)
  * [קבוצה 1: כונני USB ומצב מפתחים (2)](#קבוצה-1-כונני-usb-ומצב-מפתחים-2-פקודות)
  * [קבוצה 2: סייר קבצים, תיקיות וחיפוש (8)](#קבוצה-2-סייר-קבצים-תיקיות-וחיפוש-8-פקודות)
  * [קבוצה 3: סיסמאות תיקייה ותוכן (5)](#קבוצה-3-סיסמאות-תיקייה-ותוכן-5-פקודות)
  * [קבוצה 4: מנוע העתקת שיעורים (5)](#קבוצה-4-מנוע-העתקת-שיעורים-5-פקודות)
  * [קבוצה 5: בקשות שיעורים (5)](#קבוצה-5-בקשות-שיעורים-5-פקודות)
  * [קבוצה 6: הגדרות שורש והודעות מערכת (3)](#קבוצה-6-הגדרות-שורש-והודעות-מערכת-3-פקודות)
  * [קבוצה 7: אימות, מנהל ומערכת (9)](#קבוצה-7-אימות-מנהל-ומערכת-9-פקודות)
* [6. מודלי הנתונים המלאים ב-TypeScript](#5-מודלי-הנתונים-המלאים-typescript-definitions)
* [7. מנגנון הניווט ומחזור חיי הסשן](#6-מנגנון-הניווט-ומחזור-חיי-הסשן-navigation-lifecycle)
* [8. כתובות וירטואליות (Virtual Hosts)](#7-כתובות-וירטואליות-virtual-hosts)

---

### טבלת אינדקס מהירה: 37 פקודות (Commands Cheat Sheet)

| # | שם הפקודה (`action`) | הרשאת מנהל | קלט עיקרי (`payload`) | טיפוס פלט (`data`) | תיאור תמציתי |
| :-: | :--- | :-: | :--- | :--- | :--- |
| **1** | [`getConnectedDrives`](#cmd-getconnecteddrives) | ❌ קיוסק | — | `UsbDriveInfo[]` | קבלת רשימת כונני USB מחוברים |
| **2** | [`devToggleInternalDrives`](#cmd-devtoggleinternaldrives) | ❌ קיוסק (Dev) | — | `{ success, enabled, drives }` | טוגל הכללת כוננים פנימיים לבדיקות |
| **3** | [`getFolderTree`](#cmd-getfoldertree) | ❌ קיוסק | `{ includeFiles? }` | `FolderNode` | שליפת עץ התיקיות המלא |
| **4** | [`getFolderFiles`](#cmd-getfolderfiles) | ❌ קיוסק | `{ folderPath, password?, recursive? }` | `LessonFile[]` | שליפת קבצים בתיקייה מסוימת |
| **5** | [`browseFolder`](#cmd-browsefolder) | ❌ קיוסק | `{ path, password?, mode?, allowedUsbRoot? }` | `{ currentPath, isProtected, folders, files }` | **סייר אוניברסלי:** דפדוף בשיעורים וב-USB |
| **6** | [`searchFolderTree`](#cmd-searchfoldertree) | ❌ קיוסק | `{ query }` | `SearchTreeResult` | חיפוש גלובלי של קבצים ותיקיות |
| **7** | [`createFolder`](#cmd-createfolder) | ❌ קיוסק | `{ parentPath, folderName, allowedUsbRoot? }` | `{ success: true }` | יצירת תיקייה חדשה |
| **8** | [`renameEntry`](#cmd-renameentry) | ❌ קיוסק | `{ targetPath, newName, allowedUsbRoot? }` | `{ success: true }` | שינוי שם לקובץ או תיקייה |
| **9** | [`deleteEntry`](#cmd-deleteentry) | ❌ קיוסק | `{ targetPath, allowedUsbRoot? }` | `{ success: true }` | מחיקת קובץ או תיקייה |
| **10** | [`resolveUsbDestination`](#cmd-resolveusbdestination) | ❌ קיוסק | `{ driveLetter }` | `{ destinationPath }` | קבלת נתיב יעד מוגדר ב-USB |
| **11** | [`verifyFolderPassword`](#cmd-verifyfolderpassword) | ❌ קיוסק | `{ folderPath, password? }` | `{ isValid, isBlocked? }` | בדיקת סיסמת תיקייה מוגנת |
| **12** | [`verifyContentPassword`](#cmd-verifycontentpassword) | ❌ קיוסק | `{ password }` | `{ isValid }` | אימות מול קוד האחראי הכללי |
| **13** | [`changeContentPassword`](#cmd-changecontentpassword) | 🔒 **מנהל** | `{ newPassword }` | `{ success: true }` | שינוי קוד האחראי הראשי |
| **14** | [`setFolderPassword`](#cmd-setfolderpassword) | 🔒 **מנהל** | `{ folderPath, password? }` | `{ success: true }` | הגדרת נעילה לתיקייה |
| **15** | [`removeFolderPassword`](#cmd-removefolderpassword) | 🔒 **מנהל** | `{ folderPath }` | `{ success: true }` | הסרת הגנת סיסמה מתיקייה |
| **16** | [`startCopy`](#cmd-startcopy) | ❌ קיוסק | `{ targetDrive, files, folderPasswords?, ... }` | `{ jobId, status, totalFiles, totalBytes }` | התחלת עבודת העתקה חדשה ל-USB |
| **17** | [`appendCopy`](#cmd-appendcopy) | ❌ קיוסק | `{ jobId?, targetDrive, files, ... }` | `{ jobId, status, totalFiles, addedCount }` | הוספת קבצים לעבודה פעילה ברקע |
| **18** | [`startCopyFolder`](#cmd-startcopyfolder) | ❌ קיוסק | `{ sourceFolderPath, targetDrive, ... }` | `{ jobId, status, totalFiles, totalBytes }` | העתקת תיקייה שלמה |
| **19** | [`cancelCopy`](#cmd-cancelcopy) | ❌ קיוסק | `{ jobId }` | `{ success: boolean }` | ביטול עבודת העתקה פעילה |
| **20** | [`getActiveJobs`](#cmd-getactivejobs) | ❌ קיוסק | — | `CopyJob[]` | קבלת כל עבודות ההעתקה הפעילות |
| **21** | [`submitRequest`](#cmd-submitrequest) | ❌ קיוסק | `{ sourceFilePath, studentName, ... }` | `PendingRequest` | הגשת שיעור מ-USB לאישור מנהל |
| **22** | [`getPendingRequests`](#cmd-getpendingrequests) | 🔒 **מנהל** | — | `PendingRequest[]` | רשימת בקשות ממתינות |
| **23** | [`getAllRequests`](#cmd-getallrequests) | 🔒 **מנהל** | — | `PendingRequest[]` | היסטוריית כל הבקשות |
| **24** | [`approveRequest`](#cmd-approverequest) | 🔒 **מנהל** | `{ requestId, overrideTargetFolderPath? }` | `PendingRequest` | אישור בקשה והעברת הקובץ למאגר |
| **25** | [`rejectRequest`](#cmd-rejectrequest) | 🔒 **מנהל** | `{ requestId }` | `PendingRequest` | דחיית בקשת תלמיד |
| **26** | [`setLessonsRoot`](#cmd-setlessonsroot) | 🔒 **מנהל** | `{ newPath }` | `{ success, previousRoot, newRoot, ... }` | שינוי ספריית השיעורים הראשית |
| **27** | [`pickFolder`](#cmd-pickfolder) | 🔒 **מנהל** | `{ initialPath? }` | `{ selectedPath: string \| null }` | פתיחת דיאלוג בחירת תיקייה ב-Windows |
| **28** | [`pickAnnouncementFile`](#cmd-pickannouncementfile) | 🔒 **מנהל** | — | `{ success, fileType, content, isHtml }` | בחירת קובץ מודעה (Word/MD/Img/Txt) |
| **29** | [`loginAdmin`](#cmd-loginadmin) | ❌ קיוסק | `{ password }` | `{ success: boolean }` | כניסת מנהל (מנווט ל-Admin ב-C#) |
| **30** | [`logoutAdmin`](#cmd-logoutadmin) | 🔒 **מנהל** | — | `{ success: true }` | התנתקות מנהל (מנווט לקיוסק ב-C#) |
| **31** | [`verifyAdminPassword`](#cmd-verifyadminpassword) | ❌ קיוסק | `{ password }` | `{ isValid: boolean }` | אימות סיסמת מנהל בלבד ללא כניסה |
| **32** | [`changeAdminPassword`](#cmd-changeadminpassword) | 🔒 **מנהל** | `{ newPassword }` | `{ success: true }` | עדכון סיסמת מנהל |
| **33** | [`getConfig`](#cmd-getconfig) | ❌ קיוסק | — | `AppDesignConfig` | טעינת תצורת מיתוג, הודעות וטקסטים |
| **34** | [`updateConfig`](#cmd-updateconfig) | 🔒 **מנהל** | `AppDesignConfig` | `{ success: true }` | שמירת תצורת מערכת מעודכנת |
| **35** | [`getLogs`](#cmd-getlogs) | 🔒 **מנהל** | `{ category?, limit?, skip? }` | `LogEntry[]` | צפייה ביומן אירועים ופעילות |
| **36** | [`requestMaintenanceExit`](#cmd-requestmaintenanceexit) | 🔒 **מנהל** | `{ reason? }` | `{ success: true, exiting: true }` | שחרור נעילה ויציאה ל-Windows |
| **37** | [`getSystemInfo`](#cmd-getsysteminfo) | ❌ קיוסק | — | `{ machineName, osVersion, appVersion }` | פרטי חומרה, גרסת מערכת ושם מחשב |

---

### טבלת אינדקס מהירה: 11 אירועי Push

| אירוע (`event`) | טריגר ב-C# | טיפוס Payload (`data`) | תיאור קצר |
| :--- | :--- | :--- | :--- |
| **`usbConnected`** | חיבור כונן דיסק-און-קי | [`UsbDriveInfo`](#model-usbdriveinfo) | מעבר אוטומטי למסך בחירת שיעורים |
| **`usbDisconnected`** | ניתוק כונן דיסק-און-קי | `{ driveLetter: string }` | איפוס סשן וחזרה ל-Idle אם נותק הכונן הפעיל |
| **`drivesChanged`** | שינוי כלשהו במצבת כוננים | [`UsbDriveInfo[]`](#model-usbdriveinfo) | עדכון רשימת הכוננים הזמינים |
| **`copyProgress`** | קצב העתקה רציף | [`CopyProgress`](#model-copyprogress) | עדכון מד התקדמות, אחוזים ומהירות |
| **`copyJobCompleted`** | סיום/כישלון העתקה | [`CopyJob`](#model-copyjob) | סגירת מודאל התקדמות והצגת הודעת סיום |
| **`folderTreeChanged`** | שינוי קבצים בדיסק | `null` | רענון סייר הקבצים והחיפוש |
| **`adminSecretComboTriggered`** | הקשה סודית בפינה | `null` | פתיחת מודאל הזנת סיסמת מנהל |
| **`adminAccessGranted`** | סיסמת מנהל הצליחה | `null` | מעבר למסך הניהול (מבוצע ב-C#) |
| **`adminAccessDenied`** | סיסמת מנהל שגויה | `{ reason: string }` | ניעור מודאל הסיסמה והצגת שגיאה |
| **`returnedToKiosk`** | מנהל התנתק | `null` | חזרה למסך הקיוסק ואיפוס זיכרון |
| **`devInternalDrivesToggled`** | קיצור מקשים במצב פיתוח | `{ enabled: boolean }` | הצגת Toast על הדמיית כוננים פנימיים |

---

## 1. ארכיטקטורת הפרוטוקול וכללי סיריאליזציה

### א. ערוץ התקשורת הדו-כיווני (IPC)
* **JS ← C# (שליחת פקודות):** מתבצעת באמצעות `window.chrome.webview.postMessage(message)`.
* **C# ← JS (קבלת מענה ואירועים):** מתבצעת באמצעות האזנה ל-`window.chrome.webview.addEventListener('message', handler)`.

### ב. כללי סיריאליזציה ופורמט נתונים
1. **Property Casing:** כל השדות נשלחים ומוחזרים ב-**`camelCase`** (הוגדר דרך `JsonNamingPolicy.CamelCase`).
2. **Enums:** ערכי Enums ב-C# מסוריילים כ-**מחרוזות (Strings)** (הוגדר דרך `JsonStringEnumConverter`).
3. **סובלנות כפולה לקלט (Double-Stringify tolerance):** ה-`WebMessageRouter` ב-C# תומך הן באובייקט JSON ישיר והן במחרוזת JSON שנעשה לה `JSON.stringify` ב-JS.
4. **פסקי זמן (Timeouts) מומלצים בקליינט:**
   - פעולות עץ, סריקה וחיפוש (`getFolderTree`, `searchFolderTree`, `getFolderFiles`): **60 שניות**.
   - שאר הפקודות: **30 שניות**.

---

## 2. מבנה הודעות הפרוטוקול

### א. בקשה מה-JS ל-C# (Request Envelope)
```typescript
interface WebBridgeRequest<T = any> {
  id: string;        // מזהה ייחודי לבקשה (למשל: "req_1_1729056000000")
  action: string;    // שם הפעולה המדויק (Case-Insensitive ב-C#, מומלץ camelCase)
  payload?: T;       // אובייקט הפרמטרים (אופציונלי בפקודות ללא קלט)
}
```

### ב. מענה מ-C# ל-JS (Response Envelope)
```typescript
interface WebBridgeResponse<T = any> {
  id: string;              // תואם ל-id של הבקשה המקורית
  action: string;          // שם הפעולה שבוצעה
  success: boolean;        // true אם הפעולה הצליחה, false אם נכשלה
  data: T | null;          // תוצאת הפקודה (null בעת כישלון)
  error: string | null;    // הודעת שגיאה קריאה בעברית/אנגלית (או null בהצלחה)
  errorType: string | null;// קוד שגיאה מובנה (או null בהצלחה)
}
```

#### קודי שגיאה מובנים (`errorType`):
* `"UnauthorizedFolderAccess"` — ניסיון כניסה לתיקייה מוגנת בסיסמה ללא סיסמה או כשמצב חסימה מוחלט פעיל.
* `"AdminPermissionDenied"` — ניסיון הרצת פקודת מנהל (`RequiresAdmin: true`) כאשר העמדה נמצאת במצב קיוסק.
* `"CommandNotFound"` — פקודה שאינה מוכרת במערכת.
* `"BadRequest"` — מבנה הודעה פגום או היעדר שדה חובה.
* `"[ExceptionTypeName]"` — שגיאה פנימית אחרת (למשל `ArgumentException`, `InvalidOperationException`).

### ג. אירוע Push יזום מ-C# ל-JS (Event Push Envelope)
```typescript
interface WebBridgeEvent<T = any> {
  event: string;  // שם האירוע המדויק (למשל: "usbConnected", "copyProgress")
  data: T;        // נתוני האירוע
}
```

---

## 3. קטלוג אירועי ה-Push (11 אירועים)

| שם האירוע (`event`) | טריגר ב-C# | מבנה ה-Payload (`data`) |
| :--- | :--- | :--- |
| **`usbConnected`** | חיבור כונן USB חיצוני (או טוגל כוננים פנימיים). | `UsbDriveInfo` |
| **`usbDisconnected`** | ניתוק כונן USB. | `{ driveLetter: string }` |
| **`drivesChanged`** | שינוי במצבת הכוננים המחוברים. | `UsbDriveInfo[]` |
| **`copyProgress`** | התקדמות של עבודת העתקה פעילה (משודר בקצב רציף). | `CopyProgress` |
| **`copyJobCompleted`** | עבודת העתקה הסתיימה (בהצלחה, בשגיאה או בביטול). | `CopyJob` |
| **`folderTreeChanged`** | שירות ה-Watcher זיהה שינוי קבצים בדיסק השיעורים. | `null` |
| **`adminSecretComboTriggered`** | הפעלת טריגר מנהל סודי (הקשה בפינה או קיצור מקשים). | `null` |
| **`adminAccessGranted`** | סיסמת מנהל אומתה בהצלחה (לפני ניווט ל-Admin). | `null` |
| **`adminAccessDenied`** | הקשת סיסמת מנהל שגויה. | `{ reason: string }` |
| **`returnedToKiosk`** | מנהל התנתק או יצא (לפני ניווט חזרה ל-Kiosk). | `null` |
| **`devInternalDrivesToggled`** | קיצור מפתחים הפעיל/כיבה הדמיית כוננים פנימיים. | `{ enabled: boolean }` |

---

## 4. קטלוג 37 הפקודות (Commands)

### קבוצה 1: כונני USB ומצב מפתחים (2 פקודות)

#### 1. `getConnectedDrives` <a id="cmd-getconnecteddrives"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:** אין (`{}` או ריק).
* **Return Data:** `UsbDriveInfo[]` — מערך כוננים מחוברים.

#### 2. `devToggleInternalDrives` <a id="cmd-devtoggleinternaldrives"></a>
* **הרשאת מנהל נדרשת:** לא (`false`). פועל רק כאשר האפליקציה הופעלה עם דגל `--dev`.
* **Payload:** אין (`{}`).
* **Return Data:**
  ```typescript
  {
    success: boolean;
    enabled: boolean;        // האם כוננים פנימיים מוכללים כעת
    drives: UsbDriveInfo[];  // רשימת הכוננים המעודכנת
    message?: string;        // מוחזר אם המערכת אינה ב-Dev Mode
  }
  ```

---

### קבוצה 2: סייר קבצים, תיקיות וחיפוש (8 פקודות)

#### 3. `getFolderTree` <a id="cmd-getfoldertree"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    includeFiles?: boolean; // האם לכלול מערכי קבצים בכל צומת (ברירת מחדל: false)
  }
  ```
* **Return Data:** `FolderNode` — שורש עץ התיקיות המלא.

#### 4. `getFolderFiles` <a id="cmd-getfolderfiles"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    folderPath: string;     // נתיב יחסי של התיקייה (למשל: "עיון/בבא קמא")
    password?: string;      // סיסמת תיקייה אם מוגנת
    recursive?: boolean;    // האם לשלוף קבצים רקורסיבית מכל תת-התיקיות (ברירת מחדל: false)
  }
  ```
* **Return Data:** `LessonFile[]` — מערך קבצים בתיקייה.
* **חריגות:** זורק `UnauthorizedFolderAccess` אם התיקייה מוגנת והסיסמה שגויה/חסרה, או אם חסימת מנהל פעילה.

#### 5. `browseFolder` <a id="cmd-browsefolder"></a> *(הפקודה המרכזית לדפדוף בסייר)*
* **הרשאת מנהל נדרשת:** לא (`false`).
* **תיאור:** פקודת דפדוף אוניברסלית הפועלת הן מול ספריית השיעורים והן מול כונני USB חיצוניים.
* **Payload:**
  ```typescript
  {
    path: string;                // נתיב יחסי בספריית השיעורים, או נתיב מוחלט ב-USB (למשל "E:\\שיעורים")
    password?: string;           // סיסמת תיקייה מוגנת
    mode?: "both" | "folder" | "file"; // מה להחזיר (ברירת מחדל: "both")
    allowedUsbRoot?: string;     // חובה עבור נתיב מוחלט במצב קיוסק (למניעת זליגת נתיבים)
    allowedExtensions?: string[];// סינון סיומות (למשל [".mp3", ".wav"])
  }
  ```
* **Return Data:**
  ```typescript
  {
    currentPath: string;
    isProtected: boolean;
    folders: Array<{
      name: string;
      path: string;
      isProtected: boolean;
      subFolderCount: number;
    }>;
    files: Array<{
      fileName: string;
      relativePath: string;
      fullPath: string;
      sizeBytes: number;
      fileExtension: string;
      lastModified: string;
      duration: string;         // מפורמט, למשל "14:20" או "--"
    }>;
  }
  ```

#### 6. `searchFolderTree` <a id="cmd-searchfoldertree"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    query: string; // מחרוזת חיפוש (מינימום מומלץ בממשק: 4 תווים)
  }
  ```
* **Return Data:** `SearchTreeResult` (כולל `files: LessonFile[]`, `folders: FolderSearchResult[]`).

#### 7. `createFolder` <a id="cmd-createfolder"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    parentPath: string;      // נתיב תיקיית האב
    folderName: string;      // שם התיקייה החדשה ליצירה
    allowedUsbRoot?: string; // נדרש אם הפעולה מתבצעת על כונן USB
  }
  ```
* **Return Data:** `{ success: true }`

#### 8. `renameEntry` <a id="cmd-renameentry"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    targetPath: string;      // נתיב הקובץ/תיקייה לשינוי שם
    newName: string;         // השם החדש
    allowedUsbRoot?: string; // נדרש אם מתבצע על כונן USB
  }
  ```
* **Return Data:** `{ success: true }`

#### 9. `deleteEntry` <a id="cmd-deleteentry"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    targetPath: string;      // נתיב הקובץ/תיקייה למחיקה
    allowedUsbRoot?: string; // נדרש אם מתבצע על כונן USB
  }
  ```
* **Return Data:** `{ success: true }`

#### 10. `resolveUsbDestination` <a id="cmd-resolveusbdestination"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    driveLetter: string; // אות כונן ה-USB (למשל "E:\\")
  }
  ```
* **Return Data:**
  ```typescript
  {
    destinationPath: string; // נתיב מלא לתיקיית השיעורים שהוקצתה ב-USB (למשל "E:\\שיעורים שהועתקו")
  }
  ```

---

### קבוצה 3: סיסמאות תיקייה ותוכן (5 פקודות)

#### 11. `verifyFolderPassword` <a id="cmd-verifyfolderpassword"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    folderPath: string;
    password?: string;
  }
  ```
* **Return Data:**
  ```typescript
  {
    isValid: boolean;
    isBlocked?: boolean; // מוחזר כ-true אם מופעלת מדיניות חסימה מוחלטת של מנהל
  }
  ```

#### 12. `verifyContentPassword` <a id="cmd-verifycontentpassword"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    password: string; // אימות מול קוד האחראי/תוכן המערכתי הכללי
  }
  ```
* **Return Data:** `{ isValid: boolean }`

#### 13. `changeContentPassword` <a id="cmd-changecontentpassword"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    newPassword: string;
  }
  ```
* **Return Data:** `{ success: true }`

#### 14. `setFolderPassword` <a id="cmd-setfolderpassword"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    folderPath: string;
    password?: string; // אם ריק/חסר - נועל את התיקייה תחת סיסמת התוכן הראשית
  }
  ```
* **Return Data:** `{ success: true }`

#### 15. `removeFolderPassword` <a id="cmd-removefolderpassword"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    folderPath: string;
  }
  ```
* **Return Data:** `{ success: true }`

---

### קבוצה 4: מנוע העתקת שיעורים (5 פקודות)

#### 16. `startCopy` <a id="cmd-startcopy"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    targetDrive: string;            // אות כונן היעד (למשל "E:\\")
    files: Array<{
      sourcePath: string;           // נתיב מקור מלא בדיסק
      relativeDestinationPath?: string; // נתיב יחסי ב-USB (אם חסר, ישתמש בשם הקובץ)
      folderPassword?: string;      // סיסמה אופציונלית לקובץ מתיקייה מוגנת
    }>;
    folderPassword?: string;        // סיסמה כללית לקבצים בעבודה זו
    folderPasswords?: Record<string, string>; // מפת סיסמאות לפי נתיבי מקור
    destinationFolder?: string;     // תיקיית יעד מותאמת אישית ב-USB (אופציונלי)
    duplicateAction?: "Overwrite" | "Skip" | "Rename"; // ברירת מחדל: "Overwrite"
  }
  ```
* **Return Data:**
  ```typescript
  {
    jobId: string;
    status: string;         // למשל "Queued" | "Running"
    totalFiles: number;
    totalBytes: number;
  }
  ```

#### 17. `appendCopy` <a id="cmd-appendcopy"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **תיאור:** הוספת קבצים נוספים תוך כדי שעבודת העתקה קיימת רצה ברקע.
* **Payload:** זהה ל-`startCopy` בתוספת:
  ```typescript
  {
    jobId?: string; // מזהה העבודה להוספה (אם חסר, יוסיף לעבודה הפעילה בכונן היעד)
    // ... שאר שדות startCopy
  }
  ```
* **Return Data:**
  ```typescript
  {
    jobId: string;
    status: string;
    totalFiles: number;
    totalBytes: number;
    addedCount: number;
  }
  ```

#### 18. `startCopyFolder` <a id="cmd-startcopyfolder"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    sourceFolderPath: string;
    targetDrive: string;
    relativeTargetRoot?: string;
    folderPassword?: string;
    duplicateAction?: "Overwrite" | "Skip" | "Rename";
  }
  ```
* **Return Data:** `{ jobId: string, status: string, totalFiles: number, totalBytes: number }`

#### 19. `cancelCopy` <a id="cmd-cancelcopy"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    jobId: string;
  }
  ```
* **Return Data:** `{ success: boolean }`

#### 20. `getActiveJobs` <a id="cmd-getactivejobs"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:** אין (`{}`).
* **Return Data:** `CopyJob[]` — מערך כל עבודות ההעתקה הפעילות או הממתינות.

---

### קבוצה 5: בקשות שיעורים (5 פקודות)

#### 21. `submitRequest` <a id="cmd-submitrequest"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:**
  ```typescript
  {
    sourceFilePath: string;            // נתיב קובץ המקור ב-USB של התלמיד
    studentName: string;               // שם התלמיד
    lessonName?: string;               // שם השיעור
    note?: string;                     // הערה חופשית
    requestedTargetFolderPath?: string;// תיקיית יעד מבוקשת
  }
  ```
* **Return Data:** `PendingRequest`

#### 22. `getPendingRequests` <a id="cmd-getpendingrequests"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:** אין (`{}`).
* **Return Data:** `PendingRequest[]` — רשימת בקשות במצב `Pending`.

#### 23. `getAllRequests` <a id="cmd-getallrequests"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:** אין (`{}`).
* **Return Data:** `PendingRequest[]` — היסטוריית כל הבקשות (כולל אושרו ונדחו).

#### 24. `approveRequest` <a id="cmd-approverequest"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    requestId: string;
    overrideTargetFolderPath?: string; // דריסת תיקיית יעד ע"י המנהל
    adminPassword?: string;
  }
  ```
* **Return Data:** `PendingRequest` (בסטטוס `Approved`)

#### 25. `rejectRequest` <a id="cmd-rejectrequest"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    requestId: string;
  }
  ```
* **Return Data:** `PendingRequest` (בסטטוס `Rejected`)

---

### קבוצה 6: הגדרות שורש והודעות מערכת (3 פקודות)

#### 26. `setLessonsRoot` <a id="cmd-setlessonsroot"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    newPath: string; // נתיב חדש לספריית השיעורים
  }
  ```
* **Return Data:**
  ```typescript
  {
    success: true;
    previousRoot: string;
    newRoot: string;
    passwordsPreserved: number;
    passwordsRemapped: number;
    passwordsRemoved: number;
  }
  ```

#### 27. `pickFolder` <a id="cmd-pickfolder"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **תיאור:** פותח דיאלוג מקומי של Windows (`OpenFolderDialog`) ב-Thread הראשי לבחירת תיקייה.
* **Payload:**
  ```typescript
  {
    initialPath?: string;
  }
  ```
* **Return Data:** `{ selectedPath: string | null }`

#### 28. `pickAnnouncementFile` <a id="cmd-pickannouncementfile"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **תיאור:** פותח דיאלוג בחירת קובץ (`OpenFileDialog`) עבור תמונות, Word, Markdown או Text, וממיר את התוכן ל-HTML/DataURI מוכן לתצוגה.
* **Payload:** אין (`{}`).
* **Return Data:**
  ```typescript
  {
    success: boolean;
    cancelled?: boolean;
    filePath?: string;
    fileName?: string;
    fileType?: "image" | "docx" | "markdown" | "text";
    content?: string;     // HTML מעוצב או Data URI של תמונה
    isHtml?: boolean;
    error?: string;
  }
  ```

---

### קבוצה 7: אימות, מנהל ומערכת (9 פקודות)

#### 29. `loginAdmin` <a id="cmd-loginadmin"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **תיאור:** אימות סיסמת מנהל. אם הצליח, מעביר את ה-Backend למצב Admin ומנווט אוטומטית את ה-WebView2 למסך הניהול.
* **Payload:**
  ```typescript
  {
    password: string;
  }
  ```
* **Return Data:** `{ success: boolean }`

#### 30. `logoutAdmin` <a id="cmd-logoutadmin"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **תיאור:** מאפס את מצב המנהל ומנווט אוטומטית את ה-WebView2 חזרה למסך הקיוסק.
* **Payload:** אין (`{}`).
* **Return Data:** `{ success: true }`

#### 31. `verifyAdminPassword` <a id="cmd-verifyadminpassword"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **תיאור:** בודק תקינות סיסמת מנהל בלבד, ללא שינוי מצב המערכת או ניווט.
* **Payload:**
  ```typescript
  {
    password: string;
  }
  ```
* **Return Data:** `{ isValid: boolean }`

#### 32. `changeAdminPassword` <a id="cmd-changeadminpassword"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    newPassword: string;
  }
  ```
* **Return Data:** `{ success: true }`

#### 33. `getConfig` <a id="cmd-getconfig"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:** אין (`{}`).
* **Return Data:** `AppDesignConfig`

#### 34. `updateConfig` <a id="cmd-updateconfig"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:** `AppDesignConfig` (אובייקט קונפיגורציה מלא או חלקי).
* **Return Data:** `{ success: true }`

#### 35. `getLogs` <a id="cmd-getlogs"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **Payload:**
  ```typescript
  {
    category?: "Copy" | "Request" | "Admin" | "Security" | "System";
    limit?: number; // ברירת מחדל: 100
    skip?: number;  // ברירת מחדל: 0
  }
  ```
* **Return Data:** `LogEntry[]`

#### 36. `requestMaintenanceExit` <a id="cmd-requestmaintenanceexit"></a>
* **הרשאת מנהל נדרשת:** כן (`true`).
* **תיאור:** סוגר את נעילת הקיוסק של Windows ויוצא לשולחן העבודה לצורכי תחזוקה.
* **Payload:**
  ```typescript
  {
    reason?: "AdminRequested" | "Upgrade" | "Shutdown"; // ברירת מחדל: AdminRequested
  }
  ```
* **Return Data:** `{ success: true, exiting: true }`

#### 37. `getSystemInfo` <a id="cmd-getsysteminfo"></a>
* **הרשאת מנהל נדרשת:** לא (`false`).
* **Payload:** אין (`{}`).
* **Return Data:**
  ```typescript
  {
    machineName: string; // שם המחשב (למשל "STUDIO-PC-01")
    osVersion: string;   // שם גרסת Windows ידידותי (למשל "Windows 11 Pro")
    appVersion: string;  // "1.1.5"
  }
  ```

---

## 5. מודלי הנתונים המלאים (TypeScript Definitions)

```typescript
// --- כונן USB --- <a id="model-usbdriveinfo"></a>
export interface UsbDriveInfo {
  driveLetter: string;              // "E:\\"
  volumeLabel: string;              // "SanDisk"
  totalSizeBytes: number;           // 32000000000
  totalFreeSpaceBytes: number;      // 15400000000
  availableFreeSpaceBytes: number;  // שטח פנוי בניכוי עבודות העתקה פעילות
  driveFormat: string;              // "FAT32"
  isReady: boolean;
  displayName: string;              // "SanDisk (E:) - 14.3 GB פנוי מתוך 29.8 GB"
  formattedAvailableSpace: string;  // "14.3 GB"
  formattedTotalSize: string;       // "29.8 GB"
}

// --- קובץ שיעור --- <a id="model-lessonfile"></a>
export interface LessonFile {
  fileName: string;                 // "01-שיעור-ראשון.mp3"
  relativePath: string;             // "עיון/01-שיעור-ראשון.mp3"
  fullPath: string;                 // "C:\\Lessons\\עיון\\01-שיעור-ראשון.mp3"
  sizeBytes: number;                // 12500000
  fileExtension: string;            // ".mp3"
  lastModified: string;             // ISO Date String
  duration?: string;                // "12:45"
  formattedDuration: string;        // "12:45" או "--"
  formattedSize: string;            // "11.9 MB"
}

// --- צומת תיקייה בעץ --- <a id="model-foldernode"></a>
export interface FolderNode {
  name: string;
  relativePath: string;
  fullPath: string;
  isPasswordProtected: boolean;
  subFolders: FolderNode[];
  files: LessonFile[];
  fileCount: number;
}

// --- תוצאות חיפוש --- <a id="model-searchresult"></a>
export interface FolderSearchResult {
  name: string;
  relativePath: string;
  fullPath: string;
  fileCount: number;
}

export interface SearchTreeResult {
  files: LessonFile[];
  folders: FolderSearchResult[];
}

// --- עבודות והתקדמות העתקה --- <a id="model-copyprogress"></a>
export type CopyJobStatus =
  | "Queued"
  | "Running"
  | "Completed"
  | "CompletedWithErrors"
  | "Cancelled"
  | "Faulted";

export type CopyFileStatus =
  | "Pending"
  | "Copying"
  | "Completed"
  | "Skipped"
  | "Failed";

export interface CopyProgress {
  jobId: string;
  status: CopyJobStatus;
  currentFileName: string;
  currentFileIndex: number;
  totalFiles: number;
  currentFileBytesTransferred: number;
  currentFileTotalBytes: number;
  totalBytesTransferred: number;
  totalBytes: number;
  percentOverall: number;            // 0.0 עד 100.0
  percentCurrentFile: number;        // 0.0 עד 100.0
  bytesPerSecond: number;
  estimatedSecondsRemaining?: number | null;
  message?: string | null;
}

export interface CopyFileItem {
  sourcePath: string;
  relativeDestinationPath: string;
  destinationPath: string;
  sizeBytes: number;
  bytesTransferred: number;
  status: CopyFileStatus;
  errorMessage?: string | null;
}

// <a id="model-copyjob"></a>
export interface CopyJob {
  id: string;
  targetDrive: string;
  destinationFolder?: string | null;
  items: CopyFileItem[];
  status: CopyJobStatus;
  totalBytes: number;
  bytesTransferred: number;
  totalFiles: number;
  filesCompleted: number;
}

// --- בקשות שיעור --- <a id="model-pendingrequest"></a>
export type RequestStatus = "Pending" | "Approved" | "Rejected";

export interface PendingRequest {
  id: string;
  studentName: string;
  lessonName: string;
  note?: string | null;
  requestedTargetFolderPath?: string | null;
  originalFileName: string;
  pendingFilePath: string;
  fileSizeBytes: number;
  submittedAt: string;
  status: RequestStatus;
  reviewedAt?: string | null;
  finalTargetPath?: string | null;
  audioUrl: string; // "https://media.kiosk/{filename}"
}

// --- תצורת מערכת --- <a id="model-appdesignconfig"></a>
export interface AppDesignConfig {
  studioName: string;
  idlePromptText: string;
  copyButtonText: string;
  requestButtonText: string;
  primaryColor: string;
  backgroundColor: string;
  textColor: string;
  logoPath: string;
  backgroundImagePath: string;
  enableAnimations: boolean;
  noiseReductionFolders: string[];
  destinationFolderName: string;
  lessonsRootPath: string;
  customTexts: Record<string, string>;
  blockProtectedFoldersAccess: boolean;
  protectedFoldersBlockedMessage: string;
  idleAnnouncementEnabled: boolean;
  idleAnnouncementTitle: string;
  idleAnnouncementType: "none" | "text" | "markdown" | "image" | "docx" | "html";
  idleAnnouncementContent: string;
  idleAnnouncementFileName: string;
  idleAnnouncementAutoScroll: boolean;
  idleAnnouncementScrollSpeed: number;
}

// --- יומן אירועים (Audit Logs) --- <a id="model-logentry"></a>
export type LogCategory = "Copy" | "Request" | "Admin" | "Security" | "System";
export type LogSeverity = "Info" | "Warning" | "Error";

export interface LogEntry {
  id: string;
  timestamp: string;
  category: LogCategory;
  severity: LogSeverity;
  action: string;
  message: string;
  details: Record<string, string>;
}
```

---

## 6. מנגנון הניווט ומחזור חיי הסשן (Navigation Lifecycle)

### א. הפרדת הסשנים ב-MPA
1. **קיוסק (`https://ui.kiosk/kiosk/index.html`):** נטען כברירת מחדל עם עליית האפליקציה. סשן מבודד שבו רצות אך ורק פקודות תלמיד.
2. **ניהול (`https://ui.kiosk/admin/index.html`):** עמוד נפרד לחלוטין. נטען באותו תהליך של WebView2 אך בסביבת DOM ו-Memory מבודדת.

### ב. זרימת כניסה למנהל (Login Flow)
1. ה-JS שולח `send('loginAdmin', { password })`.
2. ה-Backend מאמת את הסיסמה.
3. אם אומתה:
   - שירות `AdminExitGate` מעביר את מצבו ל-`IsInAdminMode = true`.
   - אירוע `adminAccessGranted` נשלח ל-Web.
   - מחלקת `WebViewHost` מעניקה הרשאת ניווט זמנית (`_adminNavigationAuthorized = true`) ומפעילה `Navigate("https://ui.kiosk/admin/index.html")`.
4. בטעינת עמוד הניהול, ה-Lockdown מאפשר את הגישה (כי נתיב זה מאושר ב-Whitelist).

### ג. זרימת חזרה לקיוסק (Logout Flow)
1. מתוך מסך הניהול, ה-JS שולח `send('logoutAdmin')`.
2. ה-Backend מאפס את `AdminExitGate` (`IsInAdminMode = false`).
3. אירוע `returnedToKiosk` נשלח ל-Web.
4. `WebViewHost` מנווט חזרה ל-`"https://ui.kiosk/kiosk/index.html"`.
5. כל זיכרון המנהל נפרק ומתנקה לחלוטין.

> [!CAUTION]
> **אין לבצע ניווט עצמאי ב-JS:**
> ניסיון של קוד JavaScript לשנות ישירות את `window.location.href = '...'` ייחסם מיידית ע"י מנגנון ה-`NavigationStarting` ב-C# (כי `_adminNavigationAuthorized` יהיה `false`). הניווט **חייב** להתבצע אך ורק דרך פקודות `loginAdmin` ו-`logoutAdmin`.

---

## 7. כתובות וירטואליות (Virtual Hosts)

1. **`https://ui.kiosk/`** — ממופה אל תיקיית `ui/dist/` (או `ui/`) המקומית של האפליקציה. משמש לטעינת דפי ה-HTML, הסקריפטים (ES Modules) וה-CSS ללא מגבלות ה-CORS של פרוטוקול `file:///`.
2. **`https://media.kiosk/`** — ממופה אל תיקיית `data/pending/` המקומית. מאפשר לנגן ה-Audio ב-Admin לנגן קובצי שמע שהוגשו ע"י תלמידים ישירות ב-`<audio src="...">` בצורה מאובטחת.
