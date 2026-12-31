import * as React from 'react'
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { FileExplorer } from '@/components/FileExplorer'
import { bridge } from '@/bridge/WebBridgeClient'
import type { FolderNode, LessonFile, UsbDestinationScope, UsbDriveInfo } from '@/bridge/bridgeTypes'
import { formatDriveOptionLabel, formatHebrewSize } from '@/lib/utils'
import {
  FolderPlus,
  Edit2,
  Trash2,
  RefreshCw,
  AlertTriangle,
  Loader2,
  X,
  Check,
} from 'lucide-react'

export interface UsbOrganizerModalProps {
  open: boolean
  driveLetter: string
  connectedDrives?: UsbDriveInfo[]
  onSelectDrive?: (drive: UsbDriveInfo) => void
  defaultFolderName?: string
  scope?: UsbDestinationScope
  itemTypeLabel?: string
  onClose: () => void
}

export const UsbOrganizerModal: React.FC<UsbOrganizerModalProps> = ({
  open,
  driveLetter,
  connectedDrives,
  onSelectDrive,
  defaultFolderName = 'שיעורים שהועתקו',
  scope = 'lessons',
  itemTypeLabel = 'שיעורים',
  onClose,
}) => {
  const [managedRoot, setManagedRoot] = React.useState<string>('')
  const [currentPath, setCurrentPath] = React.useState<string>('')
  const [folders, setFolders] = React.useState<FolderNode[]>([])
  const [files, setFiles] = React.useState<LessonFile[]>([])
  const [selectedPaths, setSelectedPaths] = React.useState<Set<string>>(new Set())
  const [isLoading, setIsLoading] = React.useState<boolean>(false)
  const [error, setError] = React.useState<string | null>(null)

  // Dialog states
  const [isCreateOpen, setIsCreateOpen] = React.useState<boolean>(false)
  const [newFolderName, setNewFolderName] = React.useState<string>('')
  const [isRenameOpen, setIsRenameOpen] = React.useState<boolean>(false)
  const [renameValue, setRenameValue] = React.useState<string>('')
  const [isDeleteConfirmOpen, setIsDeleteConfirmOpen] = React.useState<boolean>(false)
  const [isActionBusy, setIsActionBusy] = React.useState<boolean>(false)

  // Initialize managedRoot on open
  React.useEffect(() => {
    if (open) {
      setSelectedPaths(new Set())
      setError(null)
      const initRoot = async () => {
        setIsLoading(true)
        try {
          const res = await bridge.send('resolveUsbDestination', { driveLetter, scope })
          const root = res?.destinationPath || `${driveLetter.replace(/[\\/]+$/, '')}\\${defaultFolderName}`
          setManagedRoot(root)
          setCurrentPath(root)
        } catch {
          const fallback = `${driveLetter.replace(/[\\/]+$/, '')}\\${defaultFolderName}`
          setManagedRoot(fallback)
          setCurrentPath(fallback)
        } finally {
          setIsLoading(false)
        }
      }
      initRoot()
    }
  }, [open, driveLetter, defaultFolderName, scope])

  // Load contents of targetPath clamped to managedRoot
  const loadFolder = React.useCallback(async (targetPath: string, root: string) => {
    if (!targetPath || !root) return

    // Security clamp: never navigate above managedRoot
    const normTarget = targetPath.replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase()
    const normRoot = root.replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase()
    const safePath =
      normTarget.startsWith(normRoot) && normTarget.length >= normRoot.length ? targetPath : root

    setIsLoading(true)
    setError(null)
    try {
      const res = await bridge.send('browseFolder', {
        path: safePath,
        mode: 'both',
        allowedUsbRoot: root,
      })

      if (res) {
        setCurrentPath(res.currentPath || safePath)

        const mappedFolders: FolderNode[] = (res.folders || []).map((f) => ({
          name: f.name,
          relativePath: f.path,
          fullPath: f.path,
          isPasswordProtected: !!f.isProtected,
          subFolders: [],
          files: [],
          fileCount: f.subFolderCount || 0,
        }))

        const mappedFiles: LessonFile[] = (res.files || []).map((f) => ({
          fileName: f.fileName,
          relativePath: f.relativePath,
          fullPath: f.fullPath,
          sizeBytes: f.sizeBytes,
          fileExtension: f.fileExtension,
          lastModified: f.lastModified,
          formattedDuration: f.duration || '--',
          formattedSize: formatHebrewSize(f.sizeBytes || 0),
        }))

        setFolders(mappedFolders)
        setFiles(mappedFiles)
        setSelectedPaths(new Set())
      }
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'שגיאה בטעינת קבצי ה-USB'
      setError(msg)
    } finally {
      setIsLoading(false)
    }
  }, [])

  React.useEffect(() => {
    if (open && managedRoot && currentPath) {
      loadFolder(currentPath, managedRoot)
    }
  }, [open, managedRoot, currentPath, loadFolder])

  // Action: Create Folder
  const handleCreateFolder = async (e: React.FormEvent) => {
    e.preventDefault()
    const trimmed = newFolderName.trim()
    if (!trimmed) return

    setIsActionBusy(true)
    setError(null)
    try {
      await bridge.send('createFolder', {
        parentPath: currentPath,
        folderName: trimmed,
        allowedUsbRoot: managedRoot,
      })
      setIsCreateOpen(false)
      setNewFolderName('')
      await loadFolder(currentPath, managedRoot)
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'שגיאה ביצירת תיקייה'
      setError(msg)
    } finally {
      setIsActionBusy(false)
    }
  }

  // Selected item evaluation for actions
  const selectedPath = selectedPaths.size === 1 ? Array.from(selectedPaths)[0] : null
  const selectedFolderObj = selectedPath
    ? folders.find((f) => f.relativePath === selectedPath || f.fullPath === selectedPath)
    : null
  const selectedFileObj = selectedPath
    ? files.find((f) => f.relativePath === selectedPath || f.fullPath === selectedPath)
    : null
  const selectedItemName = selectedFolderObj?.name || selectedFileObj?.fileName || ''

  // Action: Rename
  const handleOpenRename = () => {
    if (selectedPaths.size !== 1) return
    setRenameValue(selectedItemName)
    setIsRenameOpen(true)
  }

  const handleRenameSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!selectedPath) return
    const trimmed = renameValue.trim()
    if (!trimmed || trimmed === selectedItemName) {
      setIsRenameOpen(false)
      return
    }

    setIsActionBusy(true)
    setError(null)
    try {
      await bridge.send('renameEntry', {
        targetPath: selectedPath,
        newName: trimmed,
        allowedUsbRoot: managedRoot,
      })
      setIsRenameOpen(false)
      await loadFolder(currentPath, managedRoot)
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'שגיאה בשינוי שם'
      setError(msg)
    } finally {
      setIsActionBusy(false)
    }
  }

  // Action: Delete
  const handleDeleteConfirm = async () => {
    if (selectedPaths.size === 0) return
    setIsActionBusy(true)
    setError(null)
    try {
      for (const targetPath of selectedPaths) {
        await bridge.send('deleteEntry', {
          targetPath,
          allowedUsbRoot: managedRoot,
        })
      }
      setIsDeleteConfirmOpen(false)
      setSelectedPaths(new Set())
      await loadFolder(currentPath, managedRoot)
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'שגיאה במחיקת פריט'
      setError(msg)
    } finally {
      setIsActionBusy(false)
    }
  }

  return (
    <Dialog open={open}>
      <DialogContent
        className="w-[95vw] sm:max-w-4xl p-4 sm:p-6 bg-white border border-slate-200 shadow-2xl rounded-2xl text-slate-900 select-none z-[10000] flex flex-col h-[85vh] max-h-[85vh]"
        onPointerDownOutside={(e) => e.preventDefault()}
      >
        <DialogHeader className="text-right border-b border-slate-100 pb-3">
          <div className="flex items-center justify-between">
            <div>
              <DialogTitle className="text-lg sm:text-xl font-bold text-slate-900 flex items-center gap-2">
                <span>ארגון קבצים ב-USB</span>
                {connectedDrives && connectedDrives.length > 1 ? (
                  <select
                    aria-label="בחר כונן USB"
                    value={driveLetter}
                    onChange={(e) => {
                      const target = connectedDrives.find((d) => d.driveLetter === e.target.value)
                      if (target && onSelectDrive) onSelectDrive(target)
                    }}
                    className="text-xs font-bold text-primary bg-blue-50 border border-blue-200 rounded-md px-2 py-0.5"
                  >
                    {connectedDrives.map((d) => (
                      <option key={d.driveLetter} value={d.driveLetter}>
                        {formatDriveOptionLabel(d)}
                      </option>
                    ))}
                  </select>
                ) : (
                  <span className="text-sm font-semibold text-primary bg-blue-50 px-2 py-0.5 rounded-md border border-blue-100">
                    {driveLetter}
                  </span>
                )}
              </DialogTitle>
              <DialogDescription className="text-xs text-slate-500 mt-1">
                ניהול, סידור ומחיקת ה{itemTypeLabel} השמורים בתיקייה &apos;{defaultFolderName}&apos;
              </DialogDescription>
            </div>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={onClose}
              className="text-slate-400 hover:text-slate-700"
            >
              <X className="w-5 h-5" />
            </Button>
          </div>
        </DialogHeader>

        {/* Action Toolbar */}
        <div className="pt-2 flex flex-wrap items-center justify-between gap-2.5 text-right">
          <div className="flex items-center gap-1.5 sm:gap-2 flex-wrap">
            <Button
              type="button"
              size="sm"
              variant="outline"
              onClick={() => {
                setNewFolderName('')
                setIsCreateOpen(true)
              }}
              className="h-8 sm:h-9 px-2.5 sm:px-3 text-xs border-slate-200 hover:border-primary text-slate-700 font-semibold flex items-center gap-1.5"
            >
              <FolderPlus className="w-4 h-4 text-primary" />
              <span>תיקייה חדשה</span>
            </Button>

            <Button
              type="button"
              size="sm"
              variant="outline"
              disabled={selectedPaths.size !== 1}
              onClick={handleOpenRename}
              className="h-8 sm:h-9 px-2.5 sm:px-3 text-xs border-slate-200 hover:border-primary text-slate-700 font-semibold flex items-center gap-1.5 disabled:opacity-40"
            >
              <Edit2 className="w-4 h-4 text-amber-600" />
              <span>שינוי שם</span>
            </Button>

            <Button
              type="button"
              size="sm"
              variant="outline"
              disabled={selectedPaths.size === 0}
              onClick={() => setIsDeleteConfirmOpen(true)}
              className="h-8 sm:h-9 px-2.5 sm:px-3 text-xs border-slate-200 hover:border-rose-300 hover:bg-rose-50 text-rose-600 font-semibold flex items-center gap-1.5 disabled:opacity-40"
            >
              <Trash2 className="w-4 h-4 text-rose-600" />
              <span>מחק ({selectedPaths.size})</span>
            </Button>

            <Button
              type="button"
              size="sm"
              variant="ghost"
              onClick={() => loadFolder(currentPath, managedRoot)}
              disabled={isLoading}
              className="h-8 sm:h-9 px-2 text-slate-500 hover:text-slate-800"
              title="רענן תוכן תיקייה"
            >
              <RefreshCw className={`w-4 h-4 ${isLoading ? 'animate-spin' : ''}`} />
            </Button>
          </div>

          <div className="text-xs text-slate-500 font-medium">
            {folders.length} תיקיות, {files.length} קבצים
          </div>
        </div>

        {/* Error notification */}
        {error && (
          <div className="mt-2 p-2.5 bg-rose-50 text-rose-700 text-xs rounded-xl border border-rose-200 text-right">
            {error}
          </div>
        )}

        {/* Reusable FileExplorer Component */}
        <div className="mt-3 flex-1 overflow-hidden flex flex-col border border-slate-200 rounded-xl bg-white">
          <FileExplorer
            currentPath={currentPath}
            folders={folders}
            files={files}
            selectedPaths={selectedPaths}
            isLoading={isLoading}
            onNavigate={(newPath) => loadFolder(newPath, managedRoot)}
            onSelectionChange={setSelectedPaths}
            className="flex-1"
          />
        </div>

        {/* Footer info & Done button */}
        <DialogFooter className="pt-3 border-t border-slate-100 flex items-center justify-between">
          <div className="text-xs text-slate-500 text-right">
            {selectedPaths.size > 0 ? (
              <span className="font-semibold text-primary">
                {selectedPaths.size} פריטים נבחרו
              </span>
            ) : (
              <span>לחץ על תיקייה כדי להיכנס, או סמן צ&apos;קבוקס לפעולות</span>
            )}
          </div>
          <Button
            type="button"
            onClick={onClose}
            className="min-h-[42px] px-6 bg-slate-900 hover:bg-slate-800 text-white font-semibold text-xs rounded-xl"
          >
            <Check className="w-4 h-4 ml-1.5" />
            <span>סיום וחזרה למסך ההעתקה</span>
          </Button>
        </DialogFooter>

        {/* Sub-Dialog: Create Folder */}
        <Dialog open={isCreateOpen} onOpenChange={setIsCreateOpen}>
          <DialogContent className="sm:max-w-sm p-5 bg-white rounded-2xl z-[10010] text-right">
            <DialogHeader>
              <DialogTitle className="text-base font-bold text-slate-900">
                יצירת תיקייה חדשה ב-USB
              </DialogTitle>
              <DialogDescription className="text-xs text-slate-500">
                הזן שם עבור התיקייה החדשה:
              </DialogDescription>
            </DialogHeader>
            <form onSubmit={handleCreateFolder} className="space-y-3 pt-2">
              <Input
                value={newFolderName}
                onChange={(e) => setNewFolderName(e.target.value)}
                placeholder="לדוגמה: שיעורי הלכה"
                className="h-10 text-xs"
                autoFocus
              />
              <div className="flex items-center gap-2 pt-2">
                <Button
                  type="submit"
                  disabled={!newFolderName.trim() || isActionBusy}
                  className="flex-1 h-9 text-xs bg-primary text-white font-semibold"
                >
                  {isActionBusy ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : 'צור תיקייה'}
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setIsCreateOpen(false)}
                  className="h-9 text-xs"
                >
                  ביטול
                </Button>
              </div>
            </form>
          </DialogContent>
        </Dialog>

        {/* Sub-Dialog: Rename Item */}
        <Dialog open={isRenameOpen} onOpenChange={setIsRenameOpen}>
          <DialogContent className="sm:max-w-sm p-5 bg-white rounded-2xl z-[10010] text-right">
            <DialogHeader>
              <DialogTitle className="text-base font-bold text-slate-900">
                שינוי שם פריט
              </DialogTitle>
              <DialogDescription className="text-xs text-slate-500">
                ערוך את שם הפריט:
              </DialogDescription>
            </DialogHeader>
            <form onSubmit={handleRenameSubmit} className="space-y-3 pt-2">
              <Input
                value={renameValue}
                onChange={(e) => setRenameValue(e.target.value)}
                className="h-10 text-xs"
                autoFocus
              />
              <div className="flex items-center gap-2 pt-2">
                <Button
                  type="submit"
                  disabled={!renameValue.trim() || isActionBusy}
                  className="flex-1 h-9 text-xs bg-primary text-white font-semibold"
                >
                  {isActionBusy ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : 'שמור שם'}
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setIsRenameOpen(false)}
                  className="h-9 text-xs"
                >
                  ביטול
                </Button>
              </div>
            </form>
          </DialogContent>
        </Dialog>

        {/* Sub-Dialog: Delete Confirmation */}
        <Dialog open={isDeleteConfirmOpen} onOpenChange={setIsDeleteConfirmOpen}>
          <DialogContent className="sm:max-w-sm p-5 bg-white rounded-2xl z-[10010] text-right">
            <DialogHeader>
              <DialogTitle className="text-base font-bold text-rose-600 flex items-center gap-2">
                <AlertTriangle className="w-5 h-5 text-rose-600" />
                <span>אישור מחיקה לצמיתות</span>
              </DialogTitle>
              <DialogDescription className="text-xs text-slate-600 pt-1">
                האם אתה בטוח שברצונך למחוק {selectedPaths.size} פריטים שנבחרו מכונן ה-USB?
                פעולה זו היא בלתי הפיכה.
              </DialogDescription>
            </DialogHeader>
            <div className="flex items-center gap-2 pt-3">
              <Button
                type="button"
                onClick={handleDeleteConfirm}
                disabled={isActionBusy}
                className="flex-1 h-9 text-xs bg-rose-600 hover:bg-rose-700 text-white font-semibold"
              >
                {isActionBusy ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : 'מחק לצמיתות'}
              </Button>
              <Button
                type="button"
                variant="outline"
                onClick={() => setIsDeleteConfirmOpen(false)}
                className="h-9 text-xs"
              >
                ביטול
              </Button>
            </div>
          </DialogContent>
        </Dialog>
      </DialogContent>
    </Dialog>
  )
}
