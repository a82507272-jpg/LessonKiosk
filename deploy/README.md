# מדריך פריסה והתקנה: עמדת קיוסק שמעתא

מסמך זה מפרט את תהליך ההתקנה וההגדרה של עמדת הקיוסק על גבי מחשב Windows פיזי (Windows 10/11 Enterprise או Education).

---

## 1. דרישות קדם
1. מחשב Windows 10/11 (עדיפות לגרסת Enterprise / Education לתמיכה ב-Shell Launcher).
2. הרשאות Administrator מקומיות.
3. סביבת זמן ריצה .NET 8 Desktop Runtime מותקנת.
4. רכיב Microsoft Edge WebView2 Runtime (מותקן כברירת מחדל ב-Windows 11).

---

## 2. מבנה תיקיות ההתקנה בעמדה
מומלץ לפרוס את קבצי האפליקציה בנתיב מוגן כגון:
```
C:\LessonKiosk\
├── LessonKiosk.App.exe
├── data\
│   ├── lessons\       (מאגר קובצי השיעורים והתיקיות)
│   ├── pending\       (בקשות ממתינות של תלמידים)
│   ├── config\        (הגדרות תצורה וסיסמאות מוצפנות)
│   └── logs\          (יומן פעילות מקומי)
└── ui\
    ├── kiosk\
    ├── admin\
    └── shared\
```

---

## 3. שלבי ההתקנה באמצעות הסקריפטים

יש להריץ את ה-PowerShell כ-Administrator:

### שלב א': יצירת משתמש Kiosk מקומי והפעלת כניסה אוטומטית
```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\setup-kiosk-user.ps1 -UserName "KioskUser" -Password "YourKioskPassword123!"
```

### שלב ב': הגדרת האפליקציה כ-Shell ראשי (נעילה מוחלטת)
```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\configure-shell-launcher.ps1 -UserName "KioskUser" -AppPath "C:\LessonKiosk\LessonKiosk.App.exe"
```

---

## 4. אופן התפעול

- **הפעלה רגילה:** עם הפעלת המחשב, Windows מבצע Auto-Logon כ-`KioskUser` ומפעיל ישירות את `LessonKiosk.App.exe` בפריסת Fullscreen ללא שולחן עבודה או תפריט התחל.
- **כניסת מנהל:** חיבור מקלדת ולחיצה על `Ctrl + Alt + Shift + X` מציגה חלון סיסמה. סיסמת ברירת מחדל ראשונית: `admin` (יש להחליפה לפני מסירה לשימוש!).
- **יציאה לתחזוקת Windows:** במסך הניהול, לחיצה על "יציאה ל-Windows (תחזוקה)" סוגרת את ה-Lockdown (קוד יציאה 100), וה-Shell Launcher מעלה את שולחן העבודה של Windows לצורך עדכונים.
- **במקרה של קריסה בלתי צפויה:** ה-Shell Launcher מוגדר עם Default Action = 0, ומפעיל מחדש את תוכנת הקיוסק מיידית.
