import * as React from 'react'
import {
  FolderPlus,
  Edit2,
  Trash2,
  Lock,
  Unlock,
  FolderTree,
  ExternalLink,
  RefreshCw,
} from 'lucide-react'
import { bridge } from '@/bridge/WebBridgeClient'
import type { FolderNode, LessonFile } from '@/bridge/bridgeTypes'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import { FileExplorer } from '@/components/FileExplorer/FileExplorer'
import { AdminConfirmDialog } from '@/admin/components/AdminConfirmDialog'
import { AdminPromptDialog } from '@/admin/components/AdminPromptDialog'
import { useAdminStore } from '@/admin/store/useAdminStore'

export function FoldersPane() {
  const {
    appConfig,
    setActivePane,
    createFolder,
    renameEntry,
    deleteEntry,
    setFolderPassword,
    removeFolderPassword,
  } = useAdminStore()

  const [currentPath, setCurrentPath] = React.useState<string>('')
  const [currentFolders, setCurrentFolders] = React.useState<FolderNode[]>([])
  const [currentFiles, setCurrentFiles] = React.useState<LessonFile[]>([])
  const [selectedPaths, setSelectedPaths] = React.useState<Set<string>>(new Set())
  const [isCurrentProtected, setIsCurrentProtected] = React.useState<boolean>(false)
  const [isLoading, setIsLoading] = React.useState<boolean>(false)

  // Dialog states
  const [promptMode, setPromptMode] = React.useState<'createFolder' | 'rename' | null>(null)
  const [confirmDeleteTarget, setConfirmDeleteTarget] = React.useState<string | null>(null)
  const [confirmProtectionTarget, setConfirmProtectionTarget] = React.useState<{ path: string; isProtected: boolean } | null>(null)
  const [actionLoading, setActionLoading] = React.useState<boolean>(false)
  const [notification, setNotification] = React.useState<{ title: string; message: string; type: 'success' | 'error' } | null>(null)

  const reqCounterRef = React.useRef(0)

  // Load contents of currentPath
  const loadFolder = React.useCallback(async (path: string) => {
    const reqId = ++reqCounterRef.current
    setIsLoading(true)
    try {
      const res = await bridge.send('browseFolder', {
        path,
        mode: 'both',
      })

      if (reqId !== reqCounterRef.current) return

      if (res) {
        setCurrentPath(res.currentPath || path)
        setIsCurrentProtected(!!res.isProtected)

        const mappedFolders: FolderNode[] = (res.folders || []).map((f) => ({
          name: f.name,
          relativePath: f.path,
          fullPath: f.path,
          isPasswordProtected: !!f.isProtected,
          subFolders: [],
          files: [],
          fileCount: f.totalFileCount ?? (f.subFolderCount || 0),
          indexedSizeBytes: f.isProtected ? null : (f.totalSizeBytes ?? null),
          indexedFileCount: f.isProtected ? null : (f.totalFileCount ?? null),
        }))

        const mappedFiles: LessonFile[] = (res.files || []).map((f) => ({
          fileName: f.fileName,
          relativePath: f.relativePath,
          fullPath: f.fullPath,
          sizeBytes: f.sizeBytes,
          fileExtension: f.fileExtension,
          lastModified: f.lastModified,
          formattedDuration: f.duration || '--',
          formattedSize: `${(f.sizeBytes / (1024 * 1024)).toFixed(1)} מ"ב`,
        }))

        setCurrentFolders(mappedFolders)
        setCurrentFiles(mappedFiles)
        setSelectedPaths(new Set())

        const missingDurationPaths = mappedFiles
          .filter((f) => !f.formattedDuration || f.formattedDuration === '--')
          .map((f) => f.relativePath)
        if (missingDurationPaths.length > 0) {
          bridge
            .send('getAudioDurations', { paths: missingDurationPaths })
            .then((durRes) => {
              if (reqId !== reqCounterRef.current || !durRes?.durations) return
              setCurrentFiles((prev) =>
                prev.map((file) => {
                  const d = durRes.durations[file.relativePath]
                  return d ? { ...file, formattedDuration: d } : file
                }),
              )
            })
            .catch(() => {})
        }
      }
    } catch (err: any) {
      console.error('browseFolder error in Admin FoldersPane:', err)
      setNotification({
        title: 'שגיאה בטעינת תיקייה',
        message: err.message || 'לא ניתן לטעון את תוכן התיקייה',
        type: 'error',
      })
    } finally {
      setIsLoading(false)
    }
  }, [])

  React.useEffect(() => {
    loadFolder('')
  }, [loadFolder])

  // Selected item evaluation for actions
  const selectedPath = selectedPaths.size === 1 ? Array.from(selectedPaths)[0] : null
  const selectedFolderObj = selectedPath ? currentFolders.find((f) => f.relativePath === selectedPath) : null
  const selectedFileObj = selectedPath ? currentFiles.find((f) => f.relativePath === selectedPath) : null
  const selectedItemName = selectedFolderObj?.name || selectedFileObj?.fileName || ''

  // Is targeted item protected? (either single selected folder, or the current open folder)
  const targetProtected = selectedFolderObj ? selectedFolderObj.isPasswordProtected : isCurrentProtected
  const targetPathForProtection = selectedFolderObj ? selectedFolderObj.relativePath : currentPath
  const targetNameForProtection = selectedFolderObj ? selectedFolderObj.name : (currentPath.split(/[\\/]/).pop() || 'תיקיית שורש')

  // Action handlers
  const handleCreateFolder = async (folderName: string) => {
    setActionLoading(true)
    try {
      await createFolder(currentPath, folderName)
      setPromptMode(null)
      await loadFolder(currentPath)
      setNotification({
        title: 'תיקייה נוצרה',
        message: `התיקייה "${folderName}" נוצרה בהצלחה.`,
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה ביצירת תיקייה',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setActionLoading(false)
    }
  }

  const handleRename = async (newName: string) => {
    if (!selectedPath) return
    setActionLoading(true)
    try {
      await renameEntry(selectedPath, newName)
      setPromptMode(null)
      await loadFolder(currentPath)
      setNotification({
        title: 'שינוי שם הושלם',
        message: `השם עודכן בהצלחה ל-"${newName}".`,
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בשינוי שם',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setActionLoading(false)
    }
  }

  const handleDelete = async () => {
    if (!confirmDeleteTarget) return
    setActionLoading(true)
    try {
      await deleteEntry(confirmDeleteTarget)
      setConfirmDeleteTarget(null)
      await loadFolder(currentPath)
      setNotification({
        title: 'נמחק בהצלחה',
        message: 'הפריט נמחק מהמאגר.',
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה במחיקה',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setActionLoading(false)
    }
  }

  const handleToggleProtection = async () => {
    if (!confirmProtectionTarget) return
    setActionLoading(true)
    try {
      if (confirmProtectionTarget.isProtected) {
        await removeFolderPassword(confirmProtectionTarget.path)
        setNotification({
          title: 'הגנת תיקייה הוסרה',
          message: `הגנת קוד האחראי הוסרה מהתיקייה "${targetNameForProtection}".`,
          type: 'success',
        })
      } else {
        await setFolderPassword(confirmProtectionTarget.path)
        setNotification({
          title: 'תיקייה הוגנה',
          message: `התיקייה "${targetNameForProtection}" הוגנה בהצלחה תחת קוד האחראי הכללי של העמדה.`,
          type: 'success',
        })
      }
      setConfirmProtectionTarget(null)
      await loadFolder(currentPath)
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בהגנת תיקייה',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setActionLoading(false)
    }
  }

  return (
    <div className="space-y-4" dir="rtl">
      {/* Top Action Toolbar */}
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-card p-4 shadow-sm">
        {/* Left Side (Management buttons) */}
        <div className="flex flex-wrap items-center gap-2">
          {/* Create Folder */}
          <Button
            type="button"
            variant="default"
            size="sm"
            onClick={() => setPromptMode('createFolder')}
            className="h-10 gap-2 bg-primary px-4 text-primary-foreground hover:bg-primary/90 touch-manipulation"
          >
            <FolderPlus className="h-4 w-4" />
            <span>תיקייה חדשה</span>
          </Button>

          {/* Rename Selected */}
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={!selectedPath}
            onClick={() => setPromptMode('rename')}
            className="h-10 gap-2 touch-manipulation"
            title={!selectedPath ? 'בחר פריט לשינוי שם' : 'שינוי שם פריט'}
          >
            <Edit2 className="h-4 w-4" />
            <span>שינוי שם</span>
          </Button>

          {/* Delete Selected */}
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={!selectedPath}
            onClick={() => setConfirmDeleteTarget(selectedPath)}
            className="h-10 gap-2 border-destructive/30 text-destructive hover:bg-destructive/10 touch-manipulation"
            title={!selectedPath ? 'בחר פריט למחיקה' : 'מחיקת פריט'}
          >
            <Trash2 className="h-4 w-4" />
            <span>מחיקה</span>
          </Button>

          {/* Password Protection Toggle */}
          <Button
            type="button"
            variant={targetProtected ? 'outline' : 'secondary'}
            size="sm"
            onClick={() =>
              setConfirmProtectionTarget({
                path: targetPathForProtection,
                isProtected: targetProtected,
              })
            }
            className={`h-10 gap-2 touch-manipulation ${
              targetProtected
                ? 'border-amber-500/40 text-amber-600 hover:bg-amber-500/10 dark:text-amber-400'
                : ''
            }`}
          >
            {targetProtected ? <Unlock className="h-4 w-4" /> : <Lock className="h-4 w-4" />}
            <span>{targetProtected ? 'הסר הגנת קוד אחראי' : 'הפעל הגנת קוד אחראי'}</span>
          </Button>

          {/* Refresh Folder */}
          <Button
            type="button"
            variant="ghost"
            size="icon"
            onClick={() => loadFolder(currentPath)}
            disabled={isLoading}
            className="h-10 w-10 text-muted-foreground hover:text-foreground touch-manipulation"
            title="רענן תיקייה"
          >
            <RefreshCw className={`h-4 w-4 ${isLoading ? 'animate-spin' : ''}`} />
          </Button>
        </div>

        {/* Right Side (Root Path & Settings Shortcut) */}
        <div className="flex items-center gap-3 text-xs text-muted-foreground">
          <Badge variant="outline" className="gap-1.5 py-1 font-mono text-xs max-w-xs truncate" title={appConfig?.lessonsRootPath}>
            <FolderTree className="h-3.5 w-3.5 text-primary" />
            <span className="truncate">שורש: {appConfig?.lessonsRootPath || 'C:\\Lessons'}</span>
          </Badge>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={() => setActivePane('settings')}
            className="h-8 gap-1 text-xs text-primary hover:text-primary/90"
          >
            <span>שנה ספרייה</span>
            <ExternalLink className="h-3 w-3" />
          </Button>
        </div>
      </div>

      {/* Main File Explorer Container */}
      <div className="overflow-hidden rounded-xl border border-border bg-card shadow-sm min-h-[500px]">
        <FileExplorer
          currentPath={currentPath}
          folders={currentFolders}
          files={currentFiles}
          selectedPaths={selectedPaths}
          isLoading={isLoading}
          onNavigate={(folderPath) => loadFolder(folderPath)}
          onSelectionChange={(paths) => setSelectedPaths(paths)}
        />
      </div>

      {/* Prompt Dialog: Create Folder */}
      <AdminPromptDialog
        isOpen={promptMode === 'createFolder'}
        title="יצירת תיקייה חדשה"
        description={`התיקייה תיווצר בנתיב הנוכחי: ${currentPath || 'שיעורים (תיקיית שורש)'}`}
        placeholder="שם התיקייה החדשה"
        confirmText="צור תיקייה"
        isLoading={actionLoading}
        onConfirm={handleCreateFolder}
        onCancel={() => setPromptMode(null)}
      />

      {/* Prompt Dialog: Rename Entry */}
      <AdminPromptDialog
        isOpen={promptMode === 'rename'}
        title="שינוי שם פריט"
        description={`שנה את שמו של "${selectedItemName}":`}
        initialValue={selectedItemName}
        confirmText="שמור שם חדש"
        isLoading={actionLoading}
        onConfirm={handleRename}
        onCancel={() => setPromptMode(null)}
      />

      {/* Confirm Dialog: Delete */}
      <AdminConfirmDialog
        isOpen={!!confirmDeleteTarget}
        title="אישור מחיקת פריט"
        description={`האם אתה בטוח שברצונך למחוק את "${selectedItemName}"?\nפעולה זו תמחק את הפריט לצמיתות מהמאגר ולא ניתן לשחזרו.`}
        confirmText="מחק לצמיתות"
        cancelText="ביטול"
        isDestructive={true}
        isLoading={actionLoading}
        onConfirm={handleDelete}
        onCancel={() => setConfirmDeleteTarget(null)}
      />

      {/* Confirm Dialog: Password Protection */}
      <AdminConfirmDialog
        isOpen={!!confirmProtectionTarget}
        title={confirmProtectionTarget?.isProtected ? 'הסרת הגנת קוד אחראי' : 'הפעלת הגנת קוד אחראי'}
        description={
          confirmProtectionTarget?.isProtected
            ? `האם להסיר את הגנת קוד האחראי מהתיקייה "${targetNameForProtection}"?\nלאחר ההסרה, כל תלמיד יוכל לעיין ולהעתיק את שיעורי התיקייה באופן חופשי.`
            : `האם להגן על התיקייה "${targetNameForProtection}"?\nהתיקייה תוגן תחת "קוד האחראי" הכללי של העמדה, וכל תלמיד שירצה להיכנס אליה יתבקש להזין את הקוד.`
        }
        confirmText={confirmProtectionTarget?.isProtected ? 'הסר הגנה' : 'הפעל הגנה'}
        cancelText="ביטול"
        isDestructive={confirmProtectionTarget?.isProtected}
        isLoading={actionLoading}
        onConfirm={handleToggleProtection}
        onCancel={() => setConfirmProtectionTarget(null)}
      />

      {/* Notification Modal */}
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
