import * as React from 'react'
import {
  FolderTree,
  KeyRound,
  ShieldAlert,
  Building,
  Sparkles,
  Upload,
  Check,
  Eye,
  Trash2,
} from 'lucide-react'
import { Card, CardHeader, CardTitle, CardContent, CardDescription } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { AdminConfirmDialog } from '@/admin/components/AdminConfirmDialog'
import { useAdminStore } from '@/admin/store/useAdminStore'
import { AnnouncementRenderer } from '@/components/Announcement'

export function SettingsPane() {
  const {
    appConfig,
    systemInfo,
    setLessonsRoot,
    pickFolder,
    pickAnnouncementFile,
    changeAdminPassword,
    changePriEtzChaimPassword,
    changeContentPassword,
    updateConfig,
  } = useAdminStore()

  // Lessons Root State
  const [lessonsRoot, setLessonsRootInput] = React.useState<string>('')
  const [confirmRootChange, setConfirmRootChange] = React.useState<boolean>(false)

  // Passwords State
  const [newAdminPwd, setNewAdminPwd] = React.useState<string>('')
  const [newContentPin, setNewContentPin] = React.useState<string>('')
  const [newPecPwd, setNewPecPwd] = React.useState<string>('')

  // Policy State
  const [isPolicyBlocked, setIsPolicyBlocked] = React.useState<boolean>(false)
  const [blockedMsg, setBlockedMsg] = React.useState<string>('')

  // Branding State
  const [studioName, setStudioName] = React.useState<string>('')
  const [idlePrompt, setIdlePrompt] = React.useState<string>('')

  // Announcement State
  const [annEnabled, setAnnEnabled] = React.useState<boolean>(false)
  const [annTitle, setAnnTitle] = React.useState<string>('')
  const [annType, setAnnType] = React.useState<'none' | 'text' | 'markdown' | 'image' | 'docx' | 'html'>('none')
  const [annContent, setAnnContent] = React.useState<string>('')
  const [annFileName, setAnnFileName] = React.useState<string>('')
  const [annAutoScroll, setAnnAutoScroll] = React.useState<boolean>(true)
  const [annSpeed, setAnnSpeed] = React.useState<number>(25)

  // Status & Notification
  const [isLoading, setIsLoading] = React.useState<boolean>(false)
  const [notification, setNotification] = React.useState<{ title: string; message: string; type: 'success' | 'error' } | null>(null)

  // Synchronize state from appConfig
  React.useEffect(() => {
    if (appConfig) {
      setLessonsRootInput(appConfig.lessonsRootPath || '')
      setIsPolicyBlocked(!!appConfig.blockProtectedFoldersAccess)
      setBlockedMsg(appConfig.protectedFoldersBlockedMessage || 'תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.')
      setStudioName(appConfig.studioName || '')
      setIdlePrompt(appConfig.idlePromptText || '')

      setAnnEnabled(!!appConfig.idleAnnouncementEnabled)
      setAnnTitle(appConfig.idleAnnouncementTitle || 'הודעת מערכת')
      setAnnType(appConfig.idleAnnouncementType || 'none')
      setAnnContent(appConfig.idleAnnouncementContent || '')
      setAnnFileName(appConfig.idleAnnouncementFileName || '')
      setAnnAutoScroll(appConfig.idleAnnouncementAutoScroll !== false)
      setAnnSpeed(appConfig.idleAnnouncementScrollSpeed || 25)
    }
  }, [appConfig])

  // --- Handlers ---
  const handleBrowseFolder = async () => {
    const selected = await pickFolder(lessonsRoot)
    if (selected) {
      setLessonsRootInput(selected)
    }
  }

  const handleSaveLessonsRoot = async () => {
    if (!lessonsRoot.trim()) return
    setIsLoading(true)
    try {
      const res = await setLessonsRoot(lessonsRoot.trim())
      setConfirmRootChange(false)
      if (res.success) {
        setNotification({
          title: 'ספריית שיעורים עודכנה',
          message: `ספריית השיעורים הראשית שונתה בהצלחה לנתיב:\n${res.newRoot}`,
          type: 'success',
        })
      } else {
        setNotification({
          title: 'שגיאה בעדכון ספריית שיעורים',
          message: res.message || 'הפעולה נכשלה.',
          type: 'error',
        })
      }
    } finally {
      setIsLoading(false)
    }
  }

  const handleSaveAdminPassword = async () => {
    if (!newAdminPwd.trim()) return
    setIsLoading(true)
    try {
      await changeAdminPassword(newAdminPwd.trim())
      setNewAdminPwd('')
      setNotification({
        title: 'סיסמת מנהל עודכנה',
        message: 'סיסמת המנהל עודכנה בהצלחה ונשמרה בצורה מוצפנת.',
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בעדכון סיסמה',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsLoading(false)
    }
  }

  const handleSaveContentPin = async () => {
    if (!newContentPin.trim()) return
    setIsLoading(true)
    try {
      await changeContentPassword(newContentPin.trim())
      setNewContentPin('')
      setNotification({
        title: 'קוד אחראי עודכן',
        message: 'קוד האחראי לתיקיות מוגנות ובקשות עודכן בהצלחה.',
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בעדכון קוד אחראי',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsLoading(false)
    }
  }

  const handleSavePecPassword = async (password: string | null) => {
    setIsLoading(true)
    try {
      await changePriEtzChaimPassword(password)
      setNewPecPwd('')
      setNotification({
        title: 'סיסמת פרי עץ חיים עודכנה',
        message: password
          ? 'סיסמת אחראי "פרי עץ חיים" הוגדרה בהצלחה.'
          : 'סיסמת אחראי "פרי עץ חיים" הושבתה.',
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בעדכון סיסמה',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsLoading(false)
    }
  }

  const handleSavePolicy = async () => {
    setIsLoading(true)
    try {
      await updateConfig({
        blockProtectedFoldersAccess: isPolicyBlocked,
        protectedFoldersBlockedMessage: blockedMsg.trim(),
      })
      setNotification({
        title: 'מדיניות אבטחה נשמרה',
        message: 'מדיניות התיקיות המוגנות בקיוסק עודכנה בהצלחה.',
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בשמירת מדיניות',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsLoading(false)
    }
  }

  const handleSaveBranding = async () => {
    setIsLoading(true)
    try {
      await updateConfig({
        studioName: studioName.trim(),
        idlePromptText: idlePrompt.trim(),
      })
      setNotification({
        title: 'הגדרות מיתוג נשמרו',
        message: 'שם המוסד וטקסט ההנחיה עודכנו בהצלחה.',
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בשמירת מיתוג',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsLoading(false)
    }
  }

  const handlePickAnnouncement = async () => {
    const res = await pickAnnouncementFile()
    if (res && res.success) {
      setAnnType((res.fileType as any) || 'text')
      setAnnFileName(res.fileName || '')
      setAnnContent(res.content || '')
      if (!annTitle.trim() && res.fileName) {
        setAnnTitle(res.fileName.replace(/\.[^/.]+$/, ''))
      }
    } else if (res && res.error) {
      setNotification({
        title: 'בחירת קובץ מודעה',
        message: res.error,
        type: 'error',
      })
    }
  }

  const handleClearAnnouncement = () => {
    setAnnType('none')
    setAnnFileName('')
    setAnnContent('')
  }

  const handleSaveAnnouncement = async () => {
    setIsLoading(true)
    let finalType = annType
    if (finalType === 'none' && annContent.trim()) {
      finalType = annContent.startsWith('data:image/') ? 'image' : 'html'
    }

    try {
      await updateConfig({
        idleAnnouncementEnabled: annEnabled,
        idleAnnouncementTitle: annTitle.trim() || 'הודעת מערכת',
        idleAnnouncementType: finalType,
        idleAnnouncementContent: annContent,
        idleAnnouncementFileName: annFileName,
        idleAnnouncementAutoScroll: annAutoScroll,
        idleAnnouncementScrollSpeed: annSpeed,
      })
      setNotification({
        title: 'הודעת מערכת נשמרה',
        message: 'הודעת המערכת למסך הפתיחה נשמרה בהצלחה.',
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בשמירת הודעה',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsLoading(false)
    }
  }

  return (
    <div className="space-y-6" dir="rtl">
      {/* 1. Lessons Root Path Card */}
      <Card>
        <CardHeader>
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-blue-500/10 text-primary">
              <FolderTree className="h-5 w-5" />
            </div>
            <div>
              <CardTitle className="text-lg font-bold text-foreground">ספריית השיעורים הראשית</CardTitle>
              <CardDescription className="text-xs text-muted-foreground">
                נתיב השורש במחשב שבו מאוחסנים כל שיעורי התורה. למשתמשי הקיוסק תהיה גישה אך ורק לתיקייה זו.
              </CardDescription>
            </div>
          </div>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="flex flex-col gap-3 sm:flex-row sm:items-center">
            <Input
              value={lessonsRoot}
              onChange={(e) => setLessonsRootInput(e.target.value)}
              placeholder="C:\Lessons"
              className="h-11 font-mono text-sm"
              dir="ltr"
            />
            <Button
              type="button"
              variant="outline"
              onClick={handleBrowseFolder}
              className="h-11 gap-2 shrink-0 touch-manipulation"
            >
              <span>עיון ב-Windows...</span>
            </Button>
            <Button
              type="button"
              onClick={() => setConfirmRootChange(true)}
              disabled={!lessonsRoot.trim() || lessonsRoot.trim() === appConfig?.lessonsRootPath}
              className="h-11 gap-2 bg-primary px-5 shrink-0 text-primary-foreground hover:bg-primary/90 touch-manipulation"
            >
              <Check className="h-4 w-4" />
              <span>שמור ספריית שורש</span>
            </Button>
          </div>
        </CardContent>
      </Card>

      {/* 2. Passwords & Security Card */}
      <Card>
        <CardHeader>
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 dark:text-amber-400">
              <KeyRound className="h-5 w-5" />
            </div>
            <div>
              <CardTitle className="text-lg font-bold text-foreground">סיסמאות ובקרת גישה</CardTitle>
              <CardDescription className="text-xs text-muted-foreground">
                עדכון סיסמת מנהל, קוד אחראי כללי לתיקיות מוגנות, ומדיניות גישה בקיוסק
              </CardDescription>
            </div>
          </div>
        </CardHeader>
        <CardContent className="space-y-6">
          {/* Admin & Content Passwords Grid */}
          <div className="grid grid-cols-1 gap-6 md:grid-cols-2">
            {/* Admin Password */}
            <div className="space-y-2 rounded-lg border border-border p-4">
              <label className="text-sm font-semibold text-foreground">עדכון סיסמת מנהל ראשית:</label>
              <p className="text-xs text-muted-foreground">
                משמשת לכניסה למסך ניהול זה (מגובבת ב-PBKDF2).
              </p>
              <div className="flex items-center gap-2 pt-2">
                <Input
                  type="password"
                  value={newAdminPwd}
                  onChange={(e) => setNewAdminPwd(e.target.value)}
                  placeholder="סיסמה חדשה למנהל"
                  className="h-10 text-sm"
                  dir="ltr"
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={handleSaveAdminPassword}
                  disabled={!newAdminPwd.trim() || isLoading}
                  className="h-10 shrink-0 touch-manipulation"
                >
                  עדכן
                </Button>
              </div>
            </div>

            {/* Content PIN */}
            <div className="space-y-2 rounded-lg border border-border p-4">
              <label className="text-sm font-semibold text-foreground">עדכון "קוד אחראי" כללי:</label>
              <p className="text-xs text-muted-foreground">
                קוד נומרי משותף לפתיחת תיקיות מוגנות בקיוסק ע"י ר"מים או אחראים.
              </p>
              <div className="flex items-center gap-2 pt-2">
                <Input
                  type="password"
                  value={newContentPin}
                  onChange={(e) => setNewContentPin(e.target.value)}
                  placeholder="קוד נומרי חדש"
                  className="h-10 text-sm"
                  dir="ltr"
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={handleSaveContentPin}
                  disabled={!newContentPin.trim() || isLoading}
                  className="h-10 shrink-0 touch-manipulation"
                >
                  עדכן
                </Button>
              </div>
            </div>

            {/* Pri Etz Chaim Admin Password */}
            <div className="space-y-2 rounded-lg border border-border p-4 md:col-span-2">
              <div className="flex items-center justify-between gap-2">
                <label className="text-sm font-semibold text-foreground">סיסמת אחראי "פרי עץ חיים":</label>
                <span className={`text-xs font-semibold ${systemInfo?.hasPriEtzChaimPassword ? 'text-emerald-600' : 'text-muted-foreground'}`}>
                  {systemInfo?.hasPriEtzChaimPassword ? 'פעילה' : 'מושבתת (לא הוגדרה)'}
                </span>
              </div>
              <p className="text-xs text-muted-foreground">
                מאפשרת כניסה ישירה למסך ייבוא והחלפת תיקיית "פרי עץ חיים" בלבד (ללא גישה לשאר ההגדרות).
              </p>
              <div className="flex flex-wrap items-center gap-2 pt-2">
                <Input
                  type="password"
                  value={newPecPwd}
                  onChange={(e) => setNewPecPwd(e.target.value)}
                  placeholder="סיסמה חדשה לאחראי פרי עץ חיים"
                  className="h-10 text-sm flex-1 min-w-[200px]"
                  dir="ltr"
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => handleSavePecPassword(newPecPwd.trim())}
                  disabled={!newPecPwd.trim() || isLoading}
                  className="h-10 shrink-0 touch-manipulation"
                >
                  {systemInfo?.hasPriEtzChaimPassword ? 'עדכן' : 'הגדר'}
                </Button>
                {systemInfo?.hasPriEtzChaimPassword && (
                  <Button
                    type="button"
                    variant="ghost"
                    onClick={() => handleSavePecPassword(null)}
                    disabled={isLoading}
                    className="h-10 shrink-0 text-destructive hover:bg-destructive/10 touch-manipulation"
                  >
                    השבת סיסמה
                  </Button>
                )}
              </div>
            </div>
          </div>

          {/* Protected Folders Policy */}
          <div className="space-y-3 rounded-lg border border-border p-4">
            <div className="flex items-center gap-2 text-sm font-semibold text-foreground">
              <ShieldAlert className="h-4 w-4 text-amber-500" />
              <span>מדיניות כניסה לתיקיות מוגנות בעמדת הקיוסק:</span>
            </div>

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 pt-1">
              <label className="flex items-center gap-3 rounded-lg border border-border p-3 cursor-pointer hover:bg-muted/40">
                <input
                  type="radio"
                  name="protectedPolicy"
                  checked={!isPolicyBlocked}
                  onChange={() => setIsPolicyBlocked(false)}
                  className="h-4 w-4 text-primary accent-primary"
                />
                <div>
                  <div className="text-sm font-semibold text-foreground">דרישת קוד אחראי (PIN Pad)</div>
                  <div className="text-xs text-muted-foreground">תלמיד שמקיש על תיקייה מוגנת יתבקש להזין קוד אחראי לפתיחתה</div>
                </div>
              </label>

              <label className="flex items-center gap-3 rounded-lg border border-border p-3 cursor-pointer hover:bg-muted/40">
                <input
                  type="radio"
                  name="protectedPolicy"
                  checked={isPolicyBlocked}
                  onChange={() => setIsPolicyBlocked(true)}
                  className="h-4 w-4 text-primary accent-primary"
                />
                <div>
                  <div className="text-sm font-semibold text-foreground">חסימה מוחלטת עם הודעה</div>
                  <div className="text-xs text-muted-foreground">תלמיד שילחץ על תיקייה מוגנת יקבל הודעת חסימה ללא אפשרות הקשת קוד</div>
                </div>
              </label>
            </div>

            {isPolicyBlocked && (
              <div className="space-y-1.5 pt-2">
                <label className="text-xs font-semibold text-muted-foreground">הודעת החסימה שתוצג לתלמיד:</label>
                <Input
                  value={blockedMsg}
                  onChange={(e) => setBlockedMsg(e.target.value)}
                  placeholder="הודעת חסימה"
                  className="h-10 text-sm"
                />
              </div>
            )}

            <div className="flex justify-end pt-2">
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={handleSavePolicy}
                disabled={isLoading}
                className="h-9 px-4 text-xs font-semibold touch-manipulation"
              >
                שמור מדיניות אבטחה
              </Button>
            </div>
          </div>
        </CardContent>
      </Card>

      {/* 3. Branding & Yeshiva Info Card */}
      <Card>
        <CardHeader>
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 dark:text-emerald-400">
              <Building className="h-5 w-5" />
            </div>
            <div>
              <CardTitle className="text-lg font-bold text-foreground">מיתוג ושם העמדה</CardTitle>
              <CardDescription className="text-xs text-muted-foreground">
                התאמת שמות וטקסטים המוצגים בתפריטי הקיוסק
              </CardDescription>
            </div>
          </div>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div className="space-y-1.5">
              <label className="text-xs font-semibold text-foreground">שם המוסד / הישיבה:</label>
              <Input
                value={studioName}
                onChange={(e) => setStudioName(e.target.value)}
                placeholder="למשל: ישיבת בית יוסף"
                className="h-10 text-sm"
              />
            </div>

            <div className="space-y-1.5">
              <label className="text-xs font-semibold text-foreground">טקסט הנחיה במסך הפתיחה:</label>
              <Input
                value={idlePrompt}
                onChange={(e) => setIdlePrompt(e.target.value)}
                placeholder="למשל: חבר דיסק-און-קי לתחילת העתקה"
                className="h-10 text-sm"
              />
            </div>
          </div>

          <div className="flex justify-end pt-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleSaveBranding}
              disabled={isLoading}
              className="h-9 px-4 text-xs font-semibold touch-manipulation"
            >
              שמור הגדרות מיתוג
            </Button>
          </div>
        </CardContent>
      </Card>

      {/* 4. System Announcement Card */}
      <Card>
        <CardHeader>
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-purple-500/10 text-purple-600 dark:text-purple-400">
              <Sparkles className="h-5 w-5" />
            </div>
            <div>
              <CardTitle className="text-lg font-bold text-foreground">הודעת מערכת במסך הפתיחה (Idle)</CardTitle>
              <CardDescription className="text-xs text-muted-foreground">
                הצגת מודעה נגללת, מסמך, או תמונה במסך ההמתנה של הקיוסק
              </CardDescription>
            </div>
          </div>
        </CardHeader>
        <CardContent className="space-y-4">
          {/* Toggle Enabled */}
          <div className="flex items-center gap-3 rounded-lg border border-border p-3">
            <Checkbox
              id="ann-enabled"
              checked={annEnabled}
              onCheckedChange={(c) => setAnnEnabled(!!c)}
            />
            <label htmlFor="ann-enabled" className="text-sm font-semibold text-foreground cursor-pointer">
              הפעל הודעת מערכת במסך הפתיחה
            </label>
          </div>

          {annEnabled && (
            <div className="space-y-4 pt-1">
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div className="space-y-1.5">
                  <label className="text-xs font-semibold text-foreground">כותרת ההודעה:</label>
                  <Input
                    value={annTitle}
                    onChange={(e) => setAnnTitle(e.target.value)}
                    placeholder="הודעת הנהלה"
                    className="h-10 text-sm"
                  />
                </div>

                <div className="space-y-1.5">
                  <label className="text-xs font-semibold text-foreground">קובץ מודעה מקושר:</label>
                  <div className="flex items-center gap-2">
                    <Button
                      type="button"
                      variant="outline"
                      onClick={handlePickAnnouncement}
                      className="h-10 gap-2 text-xs touch-manipulation"
                    >
                      <Upload className="h-4 w-4" />
                      <span>בחר קובץ (Word/MD/Img/Txt)...</span>
                    </Button>
                    {annFileName && (
                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        onClick={handleClearAnnouncement}
                        className="h-10 w-10 text-destructive hover:bg-destructive/10"
                        title="נקה קובץ"
                      >
                        <Trash2 className="h-4 w-4" />
                      </Button>
                    )}
                  </div>
                  {annFileName && (
                    <p className="text-xs text-muted-foreground truncate" title={annFileName}>
                      קובץ נבחר: <strong>{annFileName}</strong>
                    </p>
                  )}
                </div>
              </div>

              {/* Content Textarea */}
              <div className="space-y-1.5">
                <label className="text-xs font-semibold text-foreground">תוכן ההודעה (טקסט או HTML):</label>
                <textarea
                  value={annContent}
                  onChange={(e) => setAnnContent(e.target.value)}
                  placeholder="הזן תוכן הודעה שיוצג בעמדה..."
                  rows={4}
                  className="w-full rounded-md border border-input bg-background p-3 text-sm ring-offset-background placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                />
              </div>

              {/* Auto Scroll and Speed */}
              <div className="flex flex-wrap items-center gap-6 rounded-lg border border-border p-3">
                <div className="flex items-center gap-2">
                  <Checkbox
                    id="ann-autoscroll"
                    checked={annAutoScroll}
                    onCheckedChange={(c) => setAnnAutoScroll(!!c)}
                  />
                  <label htmlFor="ann-autoscroll" className="text-xs font-semibold text-foreground cursor-pointer">
                    גלילה אוטומטית (Ticker)
                  </label>
                </div>

                <div className="flex items-center gap-2">
                  <span className="text-xs text-muted-foreground">מהירות גלילה:</span>
                  <input
                    type="range"
                    min={10}
                    max={60}
                    step={5}
                    value={annSpeed}
                    onChange={(e) => setAnnSpeed(parseInt(e.target.value, 10))}
                    className="h-1.5 w-24 cursor-pointer appearance-none rounded-lg bg-secondary accent-primary"
                  />
                  <span className="text-xs font-mono text-muted-foreground">{annSpeed}</span>
                </div>
              </div>

              {/* Live Preview Box */}
              <div className="space-y-2 rounded-lg border border-border bg-muted/20 p-4">
                <div className="flex items-center gap-1.5 text-xs font-semibold text-muted-foreground">
                  <Eye className="h-3.5 w-3.5" />
                  <span>תצוגה מקדימה חיה במסך הפתיחה:</span>
                </div>
                <div className="rounded border border-border bg-card p-4 min-h-[70px] max-h-[140px] overflow-y-auto text-sm text-foreground">
                  {annContent.trim() ? (
                    <AnnouncementRenderer
                      type={annType}
                      content={annContent}
                      title={annTitle}
                    />
                  ) : (
                    <span className="text-muted-foreground text-xs italic">אין תוכן להצגה</span>
                  )}
                </div>
              </div>

              <div className="flex justify-end pt-2">
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={handleSaveAnnouncement}
                  disabled={isLoading}
                  className="h-9 px-4 text-xs font-semibold touch-manipulation"
                >
                  שמור הודעת מערכת
                </Button>
              </div>
            </div>
          )}
        </CardContent>
      </Card>

      {/* Confirm Dialog: Change Lessons Root */}
      <AdminConfirmDialog
        isOpen={confirmRootChange}
        title="שינוי ספריית שיעורים ראשית"
        description={`האם אתה בטוח שברצונך לשנות את ספריית השיעורים הראשית ל:\n"${lessonsRoot}"?\n\nשים לב: למשתמשי העמדה תהיה גישה אך ורק לתיקייה זו. הגדרות סיסמה של תיקיות במיקום החדש יותאמו, והפניות לתיקיות שאינן קיימות עוד יוסרו אוטומטית.`}
        confirmText="שנה ספרייה ראשית"
        cancelText="ביטול"
        isDestructive={true}
        isLoading={isLoading}
        onConfirm={handleSaveLessonsRoot}
        onCancel={() => setConfirmRootChange(false)}
      />

      {/* General Notification Dialog */}
      {notification && (
        <AdminConfirmDialog
          isOpen={true}
          title={notification.title}
          description={notification.message}
          confirmText="הבנתי"
          cancelText=""
          onConfirm={() => setNotification(null)}
          onCancel={() => setNotification(null)}
        />
      )}
    </div>
  )
}
