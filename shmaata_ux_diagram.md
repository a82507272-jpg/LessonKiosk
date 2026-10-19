# שמעתא — מפת חוויית משתמש ותרשים UX מקיף (UX Architecture & Flowcharts)

מסמך זה מציג ניתוח מעמיק ותרשימי זרימה מלאים של חוויית המשתמש (UX/UI) במערכת **שמעתא** — עמדת קיוסק חכמה ומאובטחת להעתקת שיעורי תורה.

---

## 🧭 1. תרשים זרימת משתמש ראשית (Main User Journey)

התרשים מתאר את המסלול שעובר התלמיד או האברך מרגע הגעתו לעמדה ועד סיום הפעולה ויציאה בטוחה:

```mermaid
flowchart TD
    classDef startState fill:#1E293B,stroke:#C99A3E,stroke-width:2px,color:#F8FAFC;
    classDef viewState fill:#0F172A,stroke:#3B82F6,stroke-width:2px,color:#F8FAFC;
    classDef actionState fill:#14532D,stroke:#22C55E,stroke-width:2px,color:#F8FAFC;
    classDef modalState fill:#581C87,stroke:#A855F7,stroke-width:2px,color:#F8FAFC;
    classDef adminState fill:#7F1D1D,stroke:#EF4444,stroke-width:2px,color:#F8FAFC;

    Idle["🖥️ מסך פתיחה (Idle View)\nהודעת המתנה + כרזת הודעות + סמלי המוסד"]:::startState
    Main["🏠 מסך ראשי (Main View)\nחיפוש מהיר + שתי פעולות ראשיות"]:::viewState
    CopyView["📂 סייר העתקת שיעורים (Copy View)\nעץ שיעורים, טבלת קבצים, סינון ובחירה"]:::viewState
    ReqView["📝 טופס בקשת שיעור (Request View)\nהעלאת קובץ מה-USB לאישור מנהל"]:::viewState

    USB_In{חיבור כונן USB?}
    USB_Out{שליפת כונן USB?}
    UserChoice{איזו פעולה נבחרה?}

    Idle -->|משתמש מחבר דיסק-און-קי| USB_In
    USB_In -->|זוהה בהצלחה| Main

    Main --> UserChoice
    UserChoice -->|לחיצה על 'העתקת שיעור'| CopyView
    UserChoice -->|לחיצה על 'בקשת הוספת שיעור'| ReqView
    Main -->|חיפוש שיעור בסרגל העליון| SearchDrop["🔎 תוצאות חיפוש מהירות"]:::modalState
    SearchDrop -->|בחירת שיעור/תיקייה| CopyView

    CopyView --> SelectItems["בחירת קבצים ותיקיות שלמות\nחישוב נפח ומקום פנוי בזמן אמת"]:::actionState
    SelectItems --> DestChoice["🎯 דיאלוג בחירת יעד ב-USB\nברירת מחדל או בחירת תת-תיקייה"]:::modalState

    DestChoice --> CopyProg["⏳ חלון התקדמות העתקה (Modal)\nאחוזים, מהירות, זמן נותר, שם קובץ"]:::modalState
    CopyProg -->|לחיצה על 'המשך בחירת קבצים'| MiniWidget["⚡ ווידג'ט צף ברקע (Floating Widget)\nהעתקה ממשיכה + אפשרות להוסיף עוד שיעורים לסל"]:::actionState
    MiniWidget -->|לחיצה להרחבה| CopyProg
    CopyProg --> CompleteModal["✅ דיאלוג סיום העתקה מוצלחת\nבטוח לשליפה"]:::actionState

    ReqView --> SubmitReq["שליחת טופס + העתקת קובץ שמע ל-Pending"]:::actionState
    SubmitReq --> SuccessNotice["הודעת אישור: הבקשה ממתינה למנהל"]:::modalState
    SuccessNotice --> Main

    Main -.->|חוסר פעילות 120 שניות / שליפת USB| Idle
    CopyView -.->|שליפת USB פתאומית| Idle
    ReqView -.->|שליפת USB| Idle

    SecretTrigger["🔑 קיצור סודי / הקשה כפולה בפינה\nCtrl+Alt+Shift+X"]:::adminState
    Idle -.-> SecretTrigger
    Main -.-> SecretTrigger
    SecretTrigger --> PinModal["🔢 מסך הזנת קוד מנהל (PinPad)"]:::modalState
    PinModal -->|אימות מוצלח| AdminDashboard["🛠️ ממשק ניהול מלא (Admin Portal)"]:::adminState
```

---

## 🔄 2. תרשים מצבים מפורט (Kiosk UX State Machine)

```mermaid
stateDiagram-v2
    [*] --> Idle_State: הפעלת עמדה (Boot & Shell Lockdown)

    state Idle_State {
        [*] --> DisplayEmblemsAndPrompt
        DisplayEmblemsAndPrompt --> TickerScrolling: אם הוגדרה כרזת הודעות
    }

    Idle_State --> Main_State: חיבור USB מזוהה (WM_DEVICECHANGE)
    Main_State --> Idle_State: שליפת USB / פסק זמן אי-פעילות (120s)

    state Main_State {
        [*] --> ReadyForAction
        ReadyForAction --> SearchActive: הקלדה בסרגל חיפוש
        SearchActive --> ReadyForAction: סגירת תוצאות
    }

    Main_State --> Copy_Explorer_State: בחירה ב"העתקת שיעור"
    Copy_Explorer_State --> Main_State: לחיצה על כפתור "בית"

    state Copy_Explorer_State {
        [*] --> BrowseFolder
        BrowseFolder --> LockedFolderCheck: לחיצה על תיקייה מוגנת
        
        state LockedFolderCheck <<choice>>
        LockedFolderCheck --> BlockedNoticeModal: מדיניות חסימה מוחלטת
        LockedFolderCheck --> PinPadModal: מדיניות קוד אחראי
        
        PinPadModal --> BrowseFolder: קוד תקין (פתיחה לסשן)
        BlockedNoticeModal --> BrowseFolder: חזרה לתיקייה נוכחית

        BrowseFolder --> SelectItems: סימון צ'קבוקסים
        SelectItems --> UsbOrganizeModal: לחיצה על "ארגן ב-USB"
        UsbOrganizeModal --> BrowseFolder: סגירת סייר USB
        
        SelectItems --> DestChoiceModal: לחיצה על "העתק שיעורים"
        DestChoiceModal --> FullCopyProgressModal: אישור יעד
        
        state FullCopyProgressModal {
            [*] --> CopyingActive
            CopyingActive --> MinimizedWidget: לחיצה על "מזער" / "המשך בחירה"
            MinimizedWidget --> CopyingActive: לחיצה על הווידג'ט הצף
        }
        
        FullCopyProgressModal --> BrowseFolder: הוספת קבצים נוספים תוך כדי העתקה (Append)
        FullCopyProgressModal --> CopyCompletedDialog: 100% סיום העתקה
    }

    Main_State --> Request_State: בחירה ב"בקשת הוספת שיעור"
    Request_State --> Main_State: חזרה / סיום הגשה בהצלחה

    state Request_State {
        [*] --> FillForm
        FillForm --> BrowseUsbModal: עיון ב-USB לבחירת קובץ
        FillForm --> BrowseCatalogModal: בחירת תיקיית יעד בעץ
        FillForm --> VirtualKeyboard: הזנת שמות והערות
        VirtualKeyboard --> FillForm: סגירת מקלדת
        FillForm --> SendRequest: לחיצה על "שלח לאישור"
    }

    Idle_State --> Admin_Login: קיצור מקשים סודי / טפיחה כפולה
    Main_State --> Admin_Login: קיצור מקשים סודי
    Admin_Login --> Admin_Dashboard: קוד מנהל מאומת (PBKDF2)
    Admin_Dashboard --> Idle_State: יציאה לנעילת קיוסק
```

---

## 🗂️ 3. ארכיטקטורת מסכים וקומפוננטות UI

```mermaid
classDiagram
    class KioskShell {
        +ScreenOuterFrame
        +AdminSecretTrigger
        +PersistentStatusBar
    }

    class IdleView {
        +TripleEmblems (עטרת שלמה, שמעתא, זכרון יהודה)
        +RoyalCrownSVG
        +PromptTitle ("חבר כונן USB כדי להתחיל")
        +AnnouncementCard (תמונה / טקסט / MD / DOCX עם Autoscroll)
    }

    class MainView {
        +CompactCrestBar
        +GlobalSearchBar (חיפוש שיעורים מהיר בזמן אמת)
        +CardCopyLesson (העתקת שיעור)
        +CardRequestLesson (בקשת הוספת שיעור)
    }

    class CopyExplorerView {
        +TopNavBar (כפתור בית, כפתור תיקיית אב, Breadcrumbs)
        +FolderToolbar (כותרת תיקייה, סינון מקומי מהיר)
        +FilesLuxuryTable (מיון, צ'קבוקס בחר הכל, אורך שמע, גודל, תאריך)
        +BottomActionBar (סיכום נבחרים, מחשבון נפח, בחירת כונן, כפתור ארגון ב-USB, כפתור העתק)
    }

    class RequestView {
        +RequestTopBar
        +AudioFilePicker (קובץ מה-USB)
        +LessonNameInput
        +StudentNameInput
        +TargetFolderSelector (בחירה מעץ השיעורים)
        +NoteTextarea
        +SubmitButton
    }

    class AdminDashboard {
        +SidebarNav (לוח בקרה, שיעורים, בקשות ממתינות, העלאה, הגדרות, לוגים)
        +KPIStatsCards (כונני USB, כמות שיעורים, בקשות ממתינות, נפח פנוי)
        +FileExplorerInline (ניהול מלא: הוספה, מחיקה, שינוי שם, נעילת תיקיות)
        +PendingRequestsTable
        +DockedAudioPlayer (Soundwave, Scrubbing, 15s Skip, Speed 1x-2x, אישור/דחייה)
        +DragAndDropUploadZone
        +SettingsSections (נתיב שורש, קוד מנהל, קוד אחראי, מדיניות חסימה, מיתוג, כרזה, יציאה ל-Windows)
    }

    class SharedComponents {
        +PinPadModal (קוד מנהל / קוד אחראי)
        +FileExplorerComponent (מוטמע או מודאלי עם Root Constraint)
        +OnScreenKeyboard (עברית / אנגלית / ספרות)
        +DialogComponent (Success / Error / Warning)
        +StatusBar (שעון חי, תאריך עברי/לועזי, שם מחשב, שטח דיסק)
    }

    KioskShell *-- IdleView
    KioskShell *-- MainView
    KioskShell *-- CopyExplorerView
    KioskShell *-- RequestView
    KioskShell *-- PersistentStatusBar

    CopyExplorerView ..> SharedComponents
    RequestView ..> SharedComponents
    AdminDashboard ..> SharedComponents
```

---

## ⚡ 4. תרשים תהליך ההעתקה, בדיקת הנפח והעבודה ברקע (Copy Deep-Dive)

מנגנון ההעתקה של שמעתא כולל אבטחת מקום מראש, העתקה אטומית, אפשרות למזעור והמשך בחירה:

```mermaid
sequenceDiagram
    autonumber
    actor User as תלמיד / אברך
    participant UI as סייר ההעתקה (UI)
    participant Calc as FreeSpaceCalculator (Core)
    participant Choice as מודל בחירת יעד (UI)
    participant Service as FileCopyService (Core)
    participant Usb as כונן דיסק-און-קי (USB)
    participant Float as ווידג'ט צף ברקע

    User->>UI: בחירת קבצים ותיקיות
    UI->>Calc: בדיקת נפח נדרש מול נפח פנוי (Ledger)
    alt שטח בלתי מספיק
        UI-->>User: הצגת התרעה אדומה: "חריגה משטח פנוי! חסרים X MB" (כפתור מנוטרל)
    else שטח תקין
        UI-->>User: הצגת חיווי ירוק: "נותרו כ-X GB פנויים ב-USB"
        User->>UI: לחיצה על "העתק שיעורים"
        UI->>Choice: פתיחת מודאל בחירת יעד
        User->>Choice: בחירה: ברירת מחדל / בחירת תת-תיקייה ב-USB
        Choice-->>UI: אישור יעד מאובטח (Sandboxed)
        
        UI->>Service: קריאת startCopy(קבצים, יעד, סיסמאות)
        Service->>Service: נעילת נפח בספר החשבונות (Ledger Reservation)
        UI->>User: פתיחת חלון התקדמות מלא (אחוזים, מהירות, זמן נותר)

        opt המשתמש רוצה להמשיך לבחור שיעורים נוספים
            User->>UI: לחיצה על "המשך בחירת קבצים" / "מזער"
            UI->>Float: הצגת הווידג'ט הצף בתחתית המסך עם אחוזים ומהירות
            UI-->>User: חזרה לסייר התיקיות, איפוס הסל לבחירה חדשה
            User->>UI: בחירת שיעור נוסף ולחיצה על "+ הוסף להעתקה"
            UI->>Service: קריאת appendCopy (צירוף לעבודה הפעילה ברקע)
        end

        loop העתקה אטומית לכל קובץ
            Service->>Usb: כתיבה לקובץ זמני (.partial)
            Service->>UI: עדכון התקדמות חי (Progress Event: אחוז, קצב, שם קובץ)
            UI->>Float: עדכון הווידג'ט הצף
            Service->>Usb: שינוי שם סופי לשם המקורי (.mp3)
        end

        Service->>UI: אירוע סיום העתקה (Completed)
        UI->>User: הודעת הצלחה חגיגית: "X שיעורים הועתקו בהצלחה!"
    end
```

---

## 🎧 5. תרשים בקשת שיעור ותהליך אישור מנהל עם נגן מובנה (Request & Audio Approval Pipeline)

```mermaid
flowchart LR
    subgraph StudentFlow["ממשק התלמיד (Kiosk)"]
        A[פתיחת מסך 'בקשת שיעור'] --> B[עיון ב-USB לבחירת קובץ שמע]
        B --> C[הזנת שם שיעור, שם תלמיד והערה]
        C --> D[בחירת מיקום יעד בעץ השיעורים]
        D --> E[לחיצה על 'שלח בקשה לאישור']
        E --> F[העתקה מאובטחת לתיקיית data/pending/]
    end

    subgraph AdminFlow["ממשק המנהל (Admin Dashboard)"]
        F --> G[חיווי תג אדום בלשונית 'בקשות ממתינות']
        G --> H[צפייה בטבלת הבקשות]
        H --> I[לחיצה על 'האזן לשיעור']
        I --> J[פתיחת נגן שמע יוקרתי מעוגן תחתון]
        J --> K{החלטת מנהל}
        K -->|✓ אישור| L[העברה אוטומטית לתיקיית היעד במאגר + עדכון העץ]
        K -->|✕ דחייה| M[מחיקת קובץ ה-Pending + עדכון סטטוס]
    end
```

---

## 🛡️ 6. מעטפת האבטחה והנעילה (Enforcement & Defense-in-Depth)

מערכת ה-UX עטופה בשכבות הגנה שמבטיחות שהמשתמש אינו יכול לצאת מהתוכנה או להזיק למערכת ההפעלה:

```mermaid
flowchart TD
    subgraph UserInteractions["אינטראקציות משתמש"]
        Touch["מגע במסך (Touch & Tap)"]
        Keys["מקלדת פיזית / וירטואלית"]
        Gestures["מחוות החלקה מקצוות המסך"]
        RightClick["לחיצה ימנית בעכבר"]
    end

    subgraph LockdownCore["שכבת אכיפה (LessonKiosk.Enforcement)"]
        InputGuard["InputGuard (WH_KEYBOARD_LL)\nחסימת WinKey, Alt+Tab, Alt+F4, Ctrl+Esc, F1-F12"]
        EdgeBlock["חסימת Edge Gestures\nמניעת פתיחת מרכז ההודעות של Windows"]
        ContextMenuBlock["חסימת Context Menu & DevTools ב-WebView2"]
        ShellLauncher["Windows Shell Launcher\nריצה ישירה במקום explorer.exe (אין שורת משימות)"]
    end

    subgraph SecureApp["אפליקציית שמעתא"]
        KioskMode["ממשק קיוסק הרמטי בלבד"]
    end

    Touch --> KioskMode
    Keys --> InputGuard
    InputGuard -->|מקשים אסורים| DropKeys[נבלעים לחלוטין ברמת ה-Kernel]
    InputGuard -->|הקלדה רגילה| KioskMode
    Gestures --> EdgeBlock
    RightClick --> ContextMenuBlock
    ShellLauncher --> KioskMode
```

---

## 💎 7. סיכום עקרונות ה-UX המרכזיים

1. **אסתטיקה תורנית ומלכותית (Royal Torani Aesthetic):** שימוש בגווני זהב מעודנים, כחול כהה עמוק, סמלי מוסד מעוטרים וטיפוגרפיה מכובדת המעניקה לעמדה מראה יוקרתי של ארון ספרים יהודי מודרני.
2. **Zero Training Required:** כל אברך או תלמיד מבין את הממשק מיידית — חיבור כונן פותח את המערכת, לחיצה על תיקייה פותחת שיעורים, בחירה בלחיצה אחת ולחיצה על "העתק שיעורים".
3. **Multi-tasking חכם (העתקה ברקע):** המשתמש לא "תקוע" מול פס התקדמות; הוא יכול למזער את ההעתקה לווידג'ט צף ולהמשיך לבחור עוד שיעורים.
4. **אפס אפשרות לנזק:** בידוד מוחלט של כונן המשתמש (ארגון אך ורק בתוך תיקיית `שיעורים שהועתקו`), מניעת חריגת נפח, והעתקה עמידה בפני שליפת כונן פתאומית.
