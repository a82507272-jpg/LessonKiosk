# תוכנית יישום מפורטת - הקמת ממשק משתמש ב-React (Vite + SWC + shadcn/ui)

מסמך זה מהווה את תוכנית העבודה המעשית (Implementation Plan) להקמת ממשק המשתמש החדש של עמדת **שמעתא**, תוך מעבר לעיצוב קליל, מודרני, נגיש ומהיר.

---

## 1. שלבי הכנה (בוצעו)

- [x] **הסרת הקוד הישן:** תיקיית ה-Vanilla JS הישנה (`ui-legacy/`) נמחקה במלואה לאחר השלמת המעבר והבדיקות.
- [x] **עדכון זיכרון הפרויקט:** [`PROJECT_MEMORY.md`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/PROJECT_MEMORY.md) עודכן במבנה החדש והוסרו מוסכמות Vanilla ארכאיות.
- [x] **התקנת Node.js LTS:** התקנת סביבת הרצה ב-Windows (גרסה 20+ LTS).

---

## 2. מפרט עיצוב נגיש וצבעים ראשיים

* **פילוסופיית עיצוב:** נקי, פשוט, אינטואיטיבי ומרווח. ללא גרדיאנטים מוזהבים כבדים, ללא מסגרות כפולות וללא כתרים עמוסים.
* **פלטת צבעים נבחרת (Clean Slate & Royal Sapphire Blue):**
  * **רקע ראשי:** Slate מודרני ומרגיע (`#0F172A` במצב כהה / `#F8FAFC` במצב בהיר).
  * **כרטיסים ומשטחים:** Slate מוגבה מעט (`#1E293B`) עם גבולות עדינים ורכים (`border: 1px solid #334155`).
  * **צבע פעולה ראשי (Primary Accent):** כחול רויאל ספיר (`#2563EB` / Hover: `#1D4ED8`) לכפתורי העתקה, אישור ופעולות מרכזיות.
  * **הצלחות וחיווי USB:** ירוק אמרלד נקי (`#16A34A`).
  * **שגיאות ואזהרות חריגת שטח:** אדום מודרני מובהק (`#DC2626`).
  * **טיפוגרפיה:** גופן עברי נקי ומודרני (Heebo / Rubik) בגודל קריא מאוד למסכי מגע.
  * **מרווחי מגע (Touch-First):** גובה מינימלי של 48px לכל כפתור וצ'קבוקס.

---

## 3. שלבי הקמת הפרויקט ב-`ui/`

### שלב א': אתחול פרויקט Vite + React + SWC
```bash
npm create vite@latest ui -- --template react-swc-ts
cd ui
npm install
```

### שלב ב': התקנת Tailwind CSS וכלי עזר
```bash
npm install -D tailwindcss postcss autoprefixer tailwindcss-animate
npm install clsx tailwind-merge lucide-react
```

### שלב ג': הגדרת Path Aliases (`@/*`) ותצורת Vite
* עדכון `tsconfig.json` ו-`tsconfig.app.json` עם:
  ```json
  "paths": {
    "@/*": ["./src/*"]
  }
  ```
* עדכון `vite.config.ts` לתמיכה ב-SWC, ב-Alias וב-Multi-Page Build עבור שני עמודי הכניסה:
  * `kiosk/index.html`
  * `admin/index.html`

### שלב ד': אתחול shadcn/ui ומשיכת רכיבי הליבה
* יצירת `components.json` עם סגנון New York ונתיבי קבצים.
* משיכת הרכיבים הנחוצים:
  * `button`, `dialog`, `table`, `checkbox`, `input`, `textarea`, `select`, `slider`, `badge`, `progress`, `card`, `tabs`, `scroll-area`.

---

## 4. ארכיטקטורת רכיבי היישום ב-React

```text
ui/
├── package.json
├── vite.config.ts
├── tailwind.config.js
├── components.json
├── kiosk.html                         # Entry עבור הקיוסק
├── admin.html                         # Entry עבור הניהול
└── src/
    ├── bridge/
    │   ├── WebBridgeClient.ts         # קליינט תקשורת אסינכרוני מול C#
    │   ├── bridgeTypes.ts             # הגדרות Typescript מלאות
    │   └── browserMock.ts             # Mock לפיתוח מהיר בדפדפן
    ├── components/
    │   ├── ui/                        # רכיבי shadcn/ui הנקיים
    │   ├── StatusBar/                 # שעון חי, תאריך עברי בגימטריה וסטטוס USB
    │   ├── OnScreenKeyboard/          # מקלדת מגע בעוגן תחתון
    │   ├── PinPad/                    # מודאל הזנת סיסמה / קוד אחראי
    │   ├── FileExplorer/              # סייר קבצים נקי (עץ + טבלה + מיון עברי)
    │   └── Dialogs/                   # מודאלים גלובליים
    ├── kiosk/
    │   ├── KioskApp.tsx
    │   ├── store/useKioskStore.ts     # ניהול מצב הקיוסק (כוננים, בחירה, העתקות)
    │   └── views/
    │       ├── IdleView.tsx           # מסך פתיחה ומודעות
    │       ├── MainView.tsx           # חיפוש וכרטיסי פעולה
    │       ├── CopyView.tsx           # סייר בחירת שיעורים והעתקה
    │       └── RequestView.tsx        # טופס הגשת שיעור מ-USB
    └── admin/
        ├── AdminApp.tsx
        ├── store/useAdminStore.ts
        └── panes/
            ├── DashboardPane.tsx      # לוח בקרה
            ├── FoldersPane.tsx        # ניהול שיעורים והגנה
            ├── RequestsPane.tsx       # בקשות ממתינות + נגן שמע
            ├── UploadPane.tsx         # העלאת שיעור Drag & Drop
            ├── SettingsPane.tsx       # הגדרות שורש, מיתוג ומודעות
            └── LogsPane.tsx           # יומן מערכת
```

---

## 5. תוכנית בדיקה ואימות

1. בדיקת `npm run build` – מוודאים שהפקודה מייצרת מבנה תיקיות תקין של `kiosk/index.html` ו-`admin/index.html`.
2. הפעלת `dotnet build` לאימות תקינות ה-Backend וה-WPF (ללא שגיאות).
3. הרצת בדיקות ממוקדות (`dotnet test`) לאימות שה-WebMessageRouter מגיב כנדרש.
4. בדיקה ידנית של זמני הטעינה והתגובתיות של הממשק החדש בתוך WebView2.
