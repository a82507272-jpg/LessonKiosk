import * as React from 'react'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { FileExplorer } from '@/components/FileExplorer'
import { formatDriveOptionLabel } from '@/lib/utils'
import type { FolderNode, LessonFile, UsbDriveInfo } from '@/bridge/bridgeTypes'
import {
  ArrowLeft,
  UploadCloud,
  FolderOpen,
  Folder,
  FolderTree,
  CornerUpLeft,
  CheckCircle,
  AlertCircle,
  Plus,
  X,
  HardDrive,
} from 'lucide-react'

export const RequestView: React.FC = () => {
  const {
    selectedDrive,
    connectedDrives,
    setSelectedDrive,
    switchView,
    submitRequestWithProgress,
  } = useKioskStore()

  // Form State
  const [sourceFilePath, setSourceFilePath] = React.useState<string>('')
  const [lessonName, setLessonName] = React.useState<string>('')
  const [studentName, setStudentName] = React.useState<string>('')
  const [targetFolder, setTargetFolder] = React.useState<string>('')
  const [note, setNote] = React.useState<string>('')
  const [isSubmitting, setIsSubmitting] = React.useState<boolean>(false)
  const [feedback, setFeedback] = React.useState<{ type: 'success' | 'error'; message: string } | null>(null)

  // -------------------------------------------------------------
  // 1. USB File Picker State & Logic (FileExplorer Integration)
  // -------------------------------------------------------------
  const [pickerOpen, setPickerOpen] = React.useState<boolean>(false)
  const [pickerFolders, setPickerFolders] = React.useState<FolderNode[]>([])
  const [pickerFiles, setPickerFiles] = React.useState<LessonFile[]>([])
  const [pickerCurrentPath, setPickerCurrentPath] = React.useState<string>('')
  const [pickerLoading, setPickerLoading] = React.useState<boolean>(false)
  const [usbLoadError, setUsbLoadError] = React.useState<string | null>(null)
  const [activeUsbDrive, setActiveUsbDrive] = React.useState<UsbDriveInfo | null>(selectedDrive)

  const usbReqCounterRef = React.useRef(0)

  React.useEffect(() => {
    if (selectedDrive && !activeUsbDrive) {
      setActiveUsbDrive(selectedDrive)
    }
  }, [selectedDrive, activeUsbDrive])

  const loadUsbFolder = React.useCallback(
    async (path: string, driveOverride?: UsbDriveInfo | null) => {
      const drive = driveOverride !== undefined ? driveOverride : (activeUsbDrive || selectedDrive)
      if (!drive) return
      const reqId = ++usbReqCounterRef.current
      setPickerLoading(true)
      setUsbLoadError(null)
      try {
        const targetPath = path && path.trim() ? path : drive.driveLetter
        const res = await bridge.send('browseFolder', {
          path: targetPath,
          mode: 'both',
          allowedUsbRoot: drive.driveLetter,
          allowedExtensions: ['.mp3', '.wav', '.m4a', '.flac', '.aac', '.wma'],
        })

        if (reqId !== usbReqCounterRef.current) return

        if (res) {
          setPickerCurrentPath(res.currentPath || targetPath)
          const mappedFolders: FolderNode[] = (res.folders || []).map((f) => ({
            name: f.name,
            relativePath: f.path,
            fullPath: f.path,
            isPasswordProtected: f.isProtected,
            subFolders: [],
            files: [],
            fileCount: 0,
          }))

          const mappedFiles: LessonFile[] = (res.files || []).map((f) => ({
            fileName: f.fileName,
            relativePath: f.relativePath,
            fullPath: f.fullPath,
            sizeBytes: f.sizeBytes,
            fileExtension: f.fileExtension,
            lastModified: f.lastModified,
            formattedDuration: f.duration || '--',
            formattedSize: '',
          }))

          setPickerFolders(mappedFolders)
          setPickerFiles(mappedFiles)
        }
      } catch (err) {
        if (reqId === usbReqCounterRef.current) {
          console.warn('Failed to browse USB folder:', err)
          setUsbLoadError('שגיאה בטעינת קבצים מכונן ה-USB')
          setPickerFolders([])
          setPickerFiles([])
        }
      } finally {
        if (reqId === usbReqCounterRef.current) {
          setPickerLoading(false)
        }
      }
    },
    [activeUsbDrive, selectedDrive]
  )

  const handleOpenPicker = () => {
    const driveToUse = activeUsbDrive || selectedDrive || (connectedDrives && connectedDrives[0]) || null
    if (!driveToUse) {
      setFeedback({ type: 'error', message: 'אנא חבר כונן USB המכיל את קובץ השיעור.' })
      return
    }
    setActiveUsbDrive(driveToUse)
    setPickerOpen(true)
    loadUsbFolder(driveToUse.driveLetter, driveToUse)
  }

  const handleSelectUsbFile = (file: LessonFile) => {
    const full = file.fullPath || file.relativePath
    setSourceFilePath(full)
    if (!lessonName.trim()) {
      const baseName = file.fileName.replace(/\.[^/.]+$/, '')
      setLessonName(baseName)
    }
    setPickerOpen(false)
  }

  const handleDriveChange = (newDriveLetter: string) => {
    const target = connectedDrives?.find((d) => d.driveLetter === newDriveLetter)
    if (target) {
      setActiveUsbDrive(target)
      setSelectedDrive(target)
      loadUsbFolder(target.driveLetter, target)
    }
  }

  // -------------------------------------------------------------
  // 2. Target Repository Folder Picker & New Folder Creation
  // -------------------------------------------------------------
  const [targetPickerOpen, setTargetPickerOpen] = React.useState<boolean>(false)
  const [repoCurrentPath, setRepoCurrentPath] = React.useState<string>('')
  const [repoFolders, setRepoFolders] = React.useState<Array<{ name: string; path: string }>>([])
  const [repoLoading, setRepoLoading] = React.useState<boolean>(false)
  const [repoLoadError, setRepoLoadError] = React.useState<string | null>(null)
  const [isCreatingFolder, setIsCreatingFolder] = React.useState<boolean>(false)
  const [newFolderName, setNewFolderName] = React.useState<string>('')

  const repoReqCounterRef = React.useRef(0)

  const loadRepoFolders = React.useCallback(async (path: string) => {
    const reqId = ++repoReqCounterRef.current
    setRepoLoading(true)
    setRepoLoadError(null)
    setIsCreatingFolder(false)
    setNewFolderName('')
    try {
      const res = await bridge.send('browseFolder', {
        path: path || '',
        mode: 'folder',
      })

      if (reqId !== repoReqCounterRef.current) return

      if (res) {
        setRepoCurrentPath(res.currentPath || path || '')
        setRepoFolders(
          (res.folders || []).map((f) => ({
            name: f.name,
            path: f.path || f.name,
          }))
        )
      }
    } catch (err) {
      if (reqId === repoReqCounterRef.current) {
        console.warn('Failed to browse repository tree:', err)
        setRepoLoadError('שגיאה בטעינת תיקיות ממאגר השיעורים')
        setRepoFolders([])
      }
    } finally {
      if (reqId === repoReqCounterRef.current) {
        setRepoLoading(false)
      }
    }
  }, [])

  const canGoUpRepo = Boolean(repoCurrentPath && repoCurrentPath.trim().length > 0)

  const handleGoUpRepo = () => {
    const clean = repoCurrentPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
    const lastSlash = clean.lastIndexOf('/')
    if (lastSlash === -1) {
      loadRepoFolders('')
    } else {
      loadRepoFolders(clean.substring(0, lastSlash))
    }
  }

  const handleOpenTargetPicker = () => {
    setTargetPickerOpen(true)
    loadRepoFolders('')
  }

  const handleSelectCurrentRepoFolder = () => {
    const clean = repoCurrentPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
    setTargetFolder(clean)
    setTargetPickerOpen(false)
  }

  const handleConfirmNewFolder = () => {
    const trimmed = newFolderName.trim().replace(/[\\/:*?"<>|]/g, '')
    if (!trimmed) return
    const cleanBase = repoCurrentPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
    const fullTarget = cleanBase ? `${cleanBase}/${trimmed}` : trimmed
    setTargetFolder(fullTarget)
    setTargetPickerOpen(false)
  }

  // Auto-redirect to main view after successful submission
  const redirectTimerRef = React.useRef<ReturnType<typeof setTimeout> | null>(null)
  React.useEffect(() => {
    return () => {
      if (redirectTimerRef.current) clearTimeout(redirectTimerRef.current)
    }
  }, [])

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!sourceFilePath.trim()) {
      setFeedback({ type: 'error', message: 'יש לבחור קובץ שמע מתוך כונן ה-USB.' })
      return
    }
    if (!studentName.trim()) {
      setFeedback({ type: 'error', message: 'יש להזין את שם התלמיד/המגיש.' })
      return
    }

    setIsSubmitting(true)
    setFeedback(null)

    try {
      await submitRequestWithProgress({
        sourceFilePath: sourceFilePath.trim(),
        lessonName: lessonName.trim() || sourceFilePath.split(/[\\/]/).pop() || 'שיעור ללא שם',
        studentName: studentName.trim(),
        requestedTargetFolderPath: targetFolder.trim() || undefined,
        note: note.trim() || undefined,
      })

      setFeedback({
        type: 'success',
        message: 'בקשתך הוגשה בהצלחה! מעביר אותך חזרה למסך הראשי...',
      })

      // Reset form fields
      setSourceFilePath('')
      setLessonName('')
      setStudentName('')
      setTargetFolder('')
      setNote('')

      // Return to main menu automatically after 1.5 seconds
      redirectTimerRef.current = setTimeout(() => {
        switchView('main')
      }, 1500)
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'שגיאה בהגשת הבקשה'
      setFeedback({ type: 'error', message: msg })
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <div id="view-request" className="flex-1 flex flex-col bg-slate-50 overflow-y-auto select-none">
      {/* Top Header */}
      <header className="h-14 px-3 sm:px-6 bg-white border-b border-slate-200 flex items-center justify-between gap-2 shrink-0 shadow-2xs min-w-0">
        <Button
          type="button"
          variant="outline"
          onClick={() => switchView('main')}
          className="flex items-center gap-1.5 border border-slate-300 bg-white hover:bg-slate-50 hover:border-slate-400 active:bg-slate-100 text-slate-800 font-bold text-xs sm:text-sm h-9 px-3 rounded-xl shadow-2xs transition-all shrink-0 active:scale-95 cursor-pointer"
        >
          <ArrowLeft className="w-4 h-4" />
          <span className="hidden sm:inline">חזרה לתפריט ראשי</span>
          <span className="sm:hidden">חזרה</span>
        </Button>

        <span className="text-xs sm:text-sm font-bold text-slate-800 truncate">
          הגשת שיעור חדש מעמדתך
        </span>
      </header>

      {/* Main Form Container */}
      <div className="max-w-xl w-full mx-auto my-auto p-3 sm:p-6">
        <div className="bg-white rounded-3xl border border-slate-200 shadow-xl p-4 sm:p-8 space-y-4 sm:space-y-6">
          <div className="flex items-center gap-3 border-b border-slate-100 pb-3 sm:pb-4">
            <div className="w-10 h-10 sm:w-12 sm:h-12 rounded-2xl bg-emerald-50 text-emerald-600 flex items-center justify-center shadow-xs shrink-0">
              <UploadCloud className="w-5 h-5 sm:w-6 sm:h-6" />
            </div>
            <div>
              <h2 className="text-xl font-bold text-slate-900">
                טופס בקשת הוספת שיעור
              </h2>
              <p className="text-xs text-slate-500 font-medium">
                הקובץ והתיקייה המבוקשת יישלחו לבדיקת ואישור אחראי המערכת
              </p>
            </div>
          </div>

          {feedback && (
            <div
              className={`p-4 rounded-2xl text-sm font-medium flex items-center justify-between gap-3 ${
                feedback.type === 'success'
                  ? 'bg-emerald-50 text-emerald-800 border border-emerald-200'
                  : 'bg-rose-50 text-rose-800 border border-rose-200'
              }`}
            >
              <div className="flex items-center gap-3">
                {feedback.type === 'success' ? (
                  <CheckCircle className="w-5 h-5 shrink-0 text-emerald-600 animate-pulse" />
                ) : (
                  <AlertCircle className="w-5 h-5 shrink-0 text-rose-600" />
                )}
                <span>{feedback.message}</span>
              </div>

              {feedback.type === 'success' && (
                <Button
                  type="button"
                  size="sm"
                  onClick={() => {
                    if (redirectTimerRef.current) clearTimeout(redirectTimerRef.current)
                    switchView('main')
                  }}
                  className="h-8 px-3 text-xs font-bold bg-emerald-600 hover:bg-emerald-700 text-white rounded-lg shrink-0 shadow-xs"
                >
                  חזור עכשיו
                </Button>
              )}
            </div>
          )}

          <form
            onSubmit={handleSubmit}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && (e.target as HTMLElement)?.tagName === 'INPUT') {
                e.preventDefault()
              }
            }}
            autoComplete="off"
            className="space-y-4 text-right"
          >
            {/* Audio File Selection */}
            <div>
              <label htmlFor="source-file-path-input" className="block text-xs font-bold text-slate-700 mb-1.5">
                קובץ שמע מה-USB *
              </label>
              <div className="flex gap-2">
                <Input
                  id="source-file-path-input"
                  value={sourceFilePath}
                  onChange={(e) => setSourceFilePath(e.target.value)}
                  placeholder="בחר קובץ שמע מכונן ה-USB..."
                  className="h-12 text-sm bg-slate-50 border-slate-200 rounded-xl dir-ltr text-right"
                  readOnly
                  autoComplete="off"
                  tabIndex={-1}
                />
                <Button
                  id="btn-browse-req-file"
                  type="button"
                  variant="outline"
                  onClick={handleOpenPicker}
                  className="h-12 px-4 border-slate-200 hover:bg-slate-100 font-semibold text-slate-700 rounded-xl flex items-center gap-1.5 shrink-0"
                >
                  <FolderOpen className="w-4 h-4 text-primary" />
                  <span>עיון ב-USB</span>
                </Button>
              </div>
            </div>

            {/* Lesson Name */}
            <div>
              <label htmlFor="lesson-name-input" className="block text-xs font-bold text-slate-700 mb-1.5">
                שם השיעור / נושא *
              </label>
              <Input
                id="lesson-name-input"
                name="lesson_name_no_history"
                value={lessonName}
                onChange={(e) => setLessonName(e.target.value)}
                placeholder="למשל: שיעור בעיון - קידושין דף ב'"
                className="h-12 text-sm bg-slate-50 border-slate-200 rounded-xl"
                autoComplete="off"
                autoCorrect="off"
                spellCheck={false}
                required
              />
            </div>

            {/* Student Name */}
            <div>
              <label htmlFor="student-name-input" className="block text-xs font-bold text-slate-700 mb-1.5">
                שם התלמיד / המגיש *
              </label>
              <Input
                id="student-name-input"
                name="student_name_no_history"
                value={studentName}
                onChange={(e) => setStudentName(e.target.value)}
                placeholder="שמך המלא או שיעור/ישיבה"
                className="h-12 text-sm bg-slate-50 border-slate-200 rounded-xl"
                autoComplete="off"
                autoCorrect="off"
                autoCapitalize="off"
                spellCheck={false}
                data-lpignore="true"
                required
              />
            </div>

            {/* Target Folder (Existing or New) */}
            <div>
              <label htmlFor="target-folder-input" className="block text-xs font-bold text-slate-700 mb-1.5">
                תיקיית יעד מבוקשת במאגר (בחירה או יצירה)
              </label>
              <div className="flex gap-2">
                <div className="relative flex-1">
                  <Input
                    id="target-folder-input"
                    name="target_folder_no_history"
                    value={targetFolder}
                    onChange={(e) => setTargetFolder(e.target.value)}
                    placeholder="שורש המאגר, או בחר תיקייה בעץ..."
                    className="h-12 text-sm bg-slate-50 border-slate-200 rounded-xl pl-9"
                    autoComplete="off"
                    autoCorrect="off"
                    spellCheck={false}
                  />
                  {targetFolder && (
                    <button
                      type="button"
                      onClick={() => setTargetFolder('')}
                      className="absolute left-2.5 top-1/2 -translate-y-1/2 p-1 text-slate-400 hover:text-slate-600 rounded-lg"
                      title="נקה בחירה"
                    >
                      <X className="w-4 h-4" />
                    </button>
                  )}
                </div>
                <Button
                  type="button"
                  variant="outline"
                  onClick={handleOpenTargetPicker}
                  className="h-12 px-4 border-slate-200 hover:bg-slate-100 font-semibold text-slate-700 rounded-xl flex items-center gap-1.5 shrink-0"
                >
                  <FolderTree className="w-4 h-4 text-emerald-600" />
                  <span>בחירה מהעץ</span>
                </Button>
              </div>
              <p className="text-[11px] text-slate-400 mt-1">
                ניתן לבחור תיקייה קיימת ממאגר השיעורים, או להגדיר תיקייה חדשה שתווסף לאחר אישור האחראי.
              </p>
            </div>

            {/* Notes */}
            <div>
              <label htmlFor="request-note-input" className="block text-xs font-bold text-slate-700 mb-1.5">
                הערות נוספות למנהל (אופציונלי)
              </label>
              <Input
                id="request-note-input"
                name="request_note_no_history"
                value={note}
                onChange={(e) => setNote(e.target.value)}
                placeholder="כל מידע נוסף שיכול לעזור באישור השיעור..."
                className="h-12 text-sm bg-slate-50 border-slate-200 rounded-xl"
                autoComplete="off"
                autoCorrect="off"
                spellCheck={false}
              />
            </div>

            <div className="pt-4 flex items-center gap-3">
              <Button
                type="submit"
                disabled={isSubmitting}
                className="flex-1 min-h-[50px] bg-emerald-600 hover:bg-emerald-700 text-white font-bold text-base rounded-xl shadow-md transition-all flex items-center justify-center gap-2"
              >
                <UploadCloud className="w-5 h-5" />
                <span>{isSubmitting ? 'מגיש בקשה...' : 'שלח שיעור לאישור'}</span>
              </Button>

              <Button
                type="button"
                variant="outline"
                onClick={() => switchView('main')}
                className="min-h-[50px] px-6 border-slate-200 text-slate-700 hover:bg-slate-100 rounded-xl font-medium"
              >
                חזרה
              </Button>
            </div>
          </form>
        </div>
      </div>

      {/* ------------------------------------------------------------- */}
      {/* USB Audio File Picker Dialog (Integrated FileExplorer)       */}
      {/* ------------------------------------------------------------- */}
      <Dialog open={pickerOpen} onOpenChange={setPickerOpen}>
        <DialogContent
          className="w-[95vw] sm:max-w-2xl h-[82vh] max-h-[82vh] p-3 sm:p-6 bg-white border border-slate-200 shadow-2xl rounded-2xl text-slate-900 select-none z-[10000] flex flex-col"
          onPointerDownOutside={(e) => e.preventDefault()}
        >
          <DialogHeader className="text-right shrink-0">
            <DialogTitle className="text-base sm:text-lg font-bold text-slate-900 flex items-center justify-between">
              <span>בחר קובץ שמע מתוך כונן ה-USB</span>
              {activeUsbDrive && (
                <span className="text-xs font-normal text-slate-500 font-mono">
                  ({activeUsbDrive.driveLetter})
                </span>
              )}
            </DialogTitle>
          </DialogHeader>

          {/* Drive Selector if multiple drives connected */}
          {connectedDrives && connectedDrives.length > 1 && (
            <div className="bg-slate-50 p-2.5 rounded-xl border border-slate-200 flex flex-col sm:flex-row sm:items-center justify-between gap-2 text-xs shrink-0 w-full min-w-0">
              <div className="flex items-center gap-2 font-semibold text-slate-700 shrink-0">
                <HardDrive className="w-4 h-4 text-emerald-600 shrink-0" />
                <span>כונן מקור:</span>
              </div>
              <select
                aria-label="בחר כונן מקור"
                value={activeUsbDrive?.driveLetter || selectedDrive?.driveLetter}
                onChange={(e) => handleDriveChange(e.target.value)}
                className="w-full sm:w-auto max-w-full sm:max-w-[220px] truncate min-w-0 text-xs font-bold text-slate-800 bg-white border border-slate-300 rounded-lg px-2.5 py-1.5 shadow-2xs cursor-pointer focus:ring-1 focus:ring-primary"
              >
                {connectedDrives.map((d) => (
                  <option key={d.driveLetter} value={d.driveLetter}>
                    {formatDriveOptionLabel(d)}
                  </option>
                ))}
              </select>
            </div>
          )}

          {/* Reusable FileExplorer Component */}
          <div className="flex-1 border border-slate-200 rounded-xl overflow-hidden bg-white min-h-0 flex flex-col mt-2">
            <FileExplorer
              currentPath={pickerCurrentPath}
              folders={pickerFolders}
              files={pickerFiles}
              selectedPaths={new Set(sourceFilePath ? [sourceFilePath] : [])}
              isLoading={pickerLoading}
              errorMessage={usbLoadError}
              onNavigate={(newPath) => loadUsbFolder(newPath)}
              onSelectionChange={() => {}}
              onFileClick={handleSelectUsbFile}
              showCheckboxes={false}
              className="flex-1"
            />
          </div>
        </DialogContent>
      </Dialog>

      {/* ------------------------------------------------------------- */}
      {/* Target Repository Folder Picker & New Folder Creator Dialog  */}
      {/* ------------------------------------------------------------- */}
      <Dialog open={targetPickerOpen} onOpenChange={setTargetPickerOpen}>
        <DialogContent className="w-[95vw] sm:max-w-xl p-4 sm:p-6 bg-white border border-slate-200 shadow-2xl rounded-2xl text-slate-900 select-none z-[10000]">
          <DialogHeader className="text-right">
            <DialogTitle className="text-lg font-bold text-slate-900 flex items-center gap-2">
              <FolderTree className="w-5 h-5 text-emerald-600" />
              <span>בחירת תיקיית יעד במאגר השיעורים</span>
            </DialogTitle>
          </DialogHeader>

          {/* Current Location & Up Navigation */}
          <div className="flex items-center justify-between gap-2 p-2.5 bg-slate-50 border border-slate-200 rounded-xl">
            <div className="min-w-0 flex-1">
              <span className="text-[11px] font-bold text-slate-400 block">מיקום נוכחי בעץ:</span>
              <span className="text-xs font-bold text-slate-800 truncate block">
                {repoCurrentPath ? repoCurrentPath : '(ספריית המאגר הראשית)'}
              </span>
            </div>

            {canGoUpRepo && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={handleGoUpRepo}
                className="h-8 px-2.5 text-xs font-semibold gap-1.5 border-slate-200 text-slate-700 hover:bg-slate-100 rounded-lg shrink-0"
              >
                <CornerUpLeft className="w-3.5 h-3.5 text-primary" />
                <span>אחורה</span>
              </Button>
            )}
          </div>

          {/* Folder Tree List */}
          <div className="h-56 overflow-y-auto border border-slate-200 rounded-xl p-2 space-y-1 bg-white">
            {canGoUpRepo && (
              <div
                onClick={handleGoUpRepo}
                className="flex items-center gap-2 p-2.5 rounded-lg cursor-pointer bg-slate-50 hover:bg-slate-100 text-slate-700 font-semibold text-xs border border-slate-200 transition-colors"
              >
                <CornerUpLeft className="w-4 h-4 text-primary" />
                <span>.. (חזרה אחורה)</span>
              </div>
            )}

            {repoLoading ? (
              <div className="text-center py-10 text-slate-400 text-sm">
                טוען תיקיות מהמאגר...
              </div>
            ) : repoLoadError ? (
              <div className="text-center py-10 text-rose-500 font-medium text-sm">
                {repoLoadError}
              </div>
            ) : repoFolders.length === 0 ? (
              <div className="text-center py-10 text-slate-400 text-sm">
                אין תת-תיקיות נוספות במיקום זה
              </div>
            ) : (
              repoFolders.map((f) => (
                <div
                  key={f.path}
                  onClick={() => loadRepoFolders(f.path)}
                  className="flex items-center justify-between p-2.5 rounded-lg cursor-pointer hover:bg-emerald-50/60 text-slate-800 border border-transparent hover:border-emerald-200 transition-colors"
                >
                  <div className="flex items-center gap-2">
                    <Folder className="w-4 h-4 text-emerald-600" />
                    <span className="text-sm font-medium">{f.name}</span>
                  </div>
                  <span className="text-xs font-semibold text-emerald-700">
                    פתח תיקייה ←
                  </span>
                </div>
              ))
            )}
          </div>

          {/* New Folder Creation Accordion/Panel */}
          {isCreatingFolder ? (
            <div className="p-3 bg-emerald-50/60 border border-emerald-200 rounded-xl space-y-2">
              <label htmlFor="new-subfolder-input" className="block text-xs font-bold text-emerald-900">
                שם התיקייה החדשה שתווסף תחת &quot;{repoCurrentPath || 'ספריית המאגר'}&quot;:
              </label>
              <div className="flex gap-2">
                <Input
                  id="new-subfolder-input"
                  name="new_subfolder_no_history"
                  value={newFolderName}
                  onChange={(e) => setNewFolderName(e.target.value)}
                  placeholder="למשל: סדר מועד / פרק ראשון"
                  className="h-10 text-sm bg-white border-emerald-300 focus:border-emerald-600 rounded-lg"
                  autoComplete="off"
                  autoCorrect="off"
                  spellCheck={false}
                  autoFocus
                />
                <Button
                  type="button"
                  onClick={handleConfirmNewFolder}
                  disabled={!newFolderName.trim()}
                  className="h-10 px-4 bg-emerald-600 hover:bg-emerald-700 text-white font-bold text-xs rounded-lg shrink-0"
                >
                  בחר עם תיקייה זו
                </Button>
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => setIsCreatingFolder(false)}
                  className="h-10 px-3 text-slate-500 hover:text-slate-800 rounded-lg text-xs"
                >
                  ביטול
                </Button>
              </div>
              <p className="text-[11px] text-emerald-800">
                💡 שים לב: התיקייה החדשה תיווצר במאגר השיעורים באופן אוטומטי רק לאחר אישור הבקשה ע&quot;י האחראי.
              </p>
            </div>
          ) : (
            <div className="flex items-center justify-between gap-3 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setIsCreatingFolder(true)}
                className="h-11 px-3 text-xs font-bold gap-1.5 border-dashed border-emerald-400 text-emerald-700 hover:bg-emerald-50 rounded-xl"
              >
                <Plus className="w-4 h-4" />
                <span>צור תיקייה חדשה במיקום זה</span>
              </Button>

              <div className="flex items-center gap-2">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setTargetPickerOpen(false)}
                  className="h-11 px-4 text-xs font-semibold border-slate-200 rounded-xl"
                >
                  ביטול
                </Button>
                <Button
                  type="button"
                  onClick={handleSelectCurrentRepoFolder}
                  className="h-11 px-4 text-xs font-bold bg-emerald-600 hover:bg-emerald-700 text-white rounded-xl shadow-xs"
                >
                  בחר תיקייה נוכחית זו
                </Button>
              </div>
            </div>
          )}
        </DialogContent>
      </Dialog>
    </div>
  )
}
export default RequestView
