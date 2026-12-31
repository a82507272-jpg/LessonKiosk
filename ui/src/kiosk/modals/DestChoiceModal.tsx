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
import type { FolderNode, UsbDestinationScope, UsbDriveInfo } from '@/bridge/bridgeTypes'
import { formatDriveOptionLabel } from '@/lib/utils'
import {
  FolderCheck,
  FolderPlus,
  Loader2,
  Check,
  X,
  Plus,
  HardDrive,
} from 'lucide-react'

export interface DestChoiceModalProps {
  open: boolean
  driveLetter: string
  connectedDrives?: UsbDriveInfo[]
  onSelectDrive?: (drive: UsbDriveInfo) => void
  defaultFolderName?: string
  scope?: UsbDestinationScope
  itemTypeLabel?: string
  currentFolderName?: string | null
  hasSelection?: boolean
  onChooseDefault: () => void
  onChooseCustom: (customFolderPath: string, label?: string) => void
  onCancel: () => void
}

export const DestChoiceModal: React.FC<DestChoiceModalProps> = ({
  open,
  driveLetter,
  connectedDrives,
  onSelectDrive,
  defaultFolderName = 'שיעורים שהועתקו',
  scope = 'lessons',
  itemTypeLabel = 'שיעורים',
  currentFolderName,
  hasSelection = false,
  onChooseDefault,
  onChooseCustom,
  onCancel,
}) => {
  const [isCustomMode, setIsCustomMode] = React.useState<boolean>(false)

  // USB Folder Explorer State
  const [managedRoot, setManagedRoot] = React.useState<string>('')
  const [currentPath, setCurrentPath] = React.useState<string>('')
  const [folders, setFolders] = React.useState<FolderNode[]>([])
  const [selectedPaths, setSelectedPaths] = React.useState<Set<string>>(new Set())
  const [isLoadingFolders, setIsLoadingFolders] = React.useState<boolean>(false)
  const [errorMessage, setErrorMessage] = React.useState<string | null>(null)

  // Inline Create Folder State
  const [isCreatingFolder, setIsCreatingFolder] = React.useState<boolean>(false)
  const [newFolderName, setNewFolderName] = React.useState<string>('')
  const [isSubmittingCreate, setIsSubmittingCreate] = React.useState<boolean>(false)

  // Reset and load base destination root on modal open
  React.useEffect(() => {
    if (open) {
      setIsCustomMode(false)
      setIsCreatingFolder(false)
      setNewFolderName('')
      setSelectedPaths(new Set())
      setErrorMessage(null)

      const initManagedRoot = async () => {
        try {
          const res = await bridge.send('resolveUsbDestination', { driveLetter, scope })
          const rootPath = res?.destinationPath || `${driveLetter.replace(/[\\/]+$/, '')}\\${defaultFolderName}`
          setManagedRoot(rootPath)
          setCurrentPath(rootPath)
        } catch {
          const fallback = `${driveLetter.replace(/[\\/]+$/, '')}\\${defaultFolderName}`
          setManagedRoot(fallback)
          setCurrentPath(fallback)
        }
      }

      initManagedRoot()
    }
  }, [open, driveLetter, defaultFolderName, scope])

  // Fetch folders for custom exploration clamped to managedRoot
  const loadFolders = React.useCallback(async (targetPath: string, root: string) => {
    if (!targetPath || !root) return

    // Clamp navigation to managedRoot
    const normTarget = targetPath.replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase()
    const normRoot = root.replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase()
    const safePath =
      normTarget.startsWith(normRoot) && normTarget.length >= normRoot.length ? targetPath : root

    setIsLoadingFolders(true)
    setErrorMessage(null)
    try {
      const res = await bridge.send('browseFolder', {
        path: safePath,
        mode: 'folder',
        allowedUsbRoot: root,
      })

      if (res) {
        setCurrentPath(res.currentPath || safePath)
        const mapped: FolderNode[] = (res.folders || []).map((f) => ({
          name: f.name,
          relativePath: f.path,
          fullPath: f.path,
          isPasswordProtected: !!f.isProtected,
          subFolders: [],
          files: [],
          fileCount: f.subFolderCount || 0,
        }))
        setFolders(mapped)
        setSelectedPaths(new Set())
      }
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'שגיאה בטעינת תיקיות ה-USB'
      setErrorMessage(msg)
    } finally {
      setIsLoadingFolders(false)
    }
  }, [])

  // When switching to custom mode, load currentPath
  React.useEffect(() => {
    if (isCustomMode && managedRoot) {
      loadFolders(currentPath || managedRoot, managedRoot)
    }
  }, [isCustomMode, managedRoot, currentPath, loadFolders])

  const handleCreateFolder = async (e: React.FormEvent) => {
    e.preventDefault()
    const trimmed = newFolderName.trim()
    if (!trimmed) return

    setIsSubmittingCreate(true)
    setErrorMessage(null)
    try {
      await bridge.send('createFolder', {
        parentPath: currentPath,
        folderName: trimmed,
        allowedUsbRoot: managedRoot,
      })
      setNewFolderName('')
      setIsCreatingFolder(false)
      await loadFolders(currentPath, managedRoot)
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'שגיאה ביצירת התיקייה'
      setErrorMessage(msg)
    } finally {
      setIsSubmittingCreate(false)
    }
  }

  // Selected folder or current path
  const selectedPath = selectedPaths.size === 1 ? Array.from(selectedPaths)[0] : null
  const selectedFolderObj = selectedPath
    ? folders.find((f) => f.relativePath === selectedPath || f.fullPath === selectedPath)
    : null

  const handleConfirmSelection = () => {
    const target = selectedFolderObj?.fullPath || selectedFolderObj?.relativePath || currentPath
    const isRoot = target.toLowerCase() === managedRoot.toLowerCase()
    if (isRoot) {
      onChooseDefault()
    } else {
      const label = selectedFolderObj?.name || target.split(/[\\/]/).pop() || target
      onChooseCustom(target, label)
    }
  }

  const isDefaultSelected = !currentFolderName || currentFolderName === defaultFolderName

  return (
    <Dialog open={open}>
      <DialogContent
        className={`p-4 sm:p-6 bg-white border border-slate-200 shadow-2xl rounded-2xl text-slate-900 select-none z-[10000] transition-all flex flex-col ${
          isCustomMode ? 'w-[95vw] sm:max-w-2xl h-[82vh] max-h-[82vh]' : 'w-[95vw] sm:max-w-md'
        }`}
        onPointerDownOutside={(e) => e.preventDefault()}
      >
        <DialogHeader className="text-right">
          <DialogTitle className="text-lg font-bold text-slate-900">
            בחירת יעד העתקה ב-USB ({driveLetter})
          </DialogTitle>
          <DialogDescription className="text-sm text-slate-500">
            {hasSelection
              ? `לאיזו תיקייה בכונן ה-USB ברצונך להעתיק את ה${itemTypeLabel} שנבחרו?`
              : `הגדר מראש את התיקייה שאליה יועתקו ה${itemTypeLabel} בכונן ה-USB:`}
          </DialogDescription>
        </DialogHeader>

        {/* Drive Selector if multiple drives connected */}
        {connectedDrives && connectedDrives.length > 1 && (
          <div className="bg-slate-50 p-2.5 rounded-xl border border-slate-200 flex flex-col sm:flex-row sm:items-center justify-between gap-2 text-xs mt-2 w-full min-w-0">
            <div className="flex items-center gap-2 font-semibold text-slate-700 shrink-0">
              <HardDrive className="w-4 h-4 text-emerald-600 shrink-0" />
              <span>כונן יעד להעתקה:</span>
            </div>
            <select
              aria-label="בחר כונן יעד"
              value={driveLetter}
              onChange={(e) => {
                const target = connectedDrives.find((d) => d.driveLetter === e.target.value)
                if (target && onSelectDrive) {
                  onSelectDrive(target)
                }
              }}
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

        {!isCustomMode ? (
          <div className="py-4 space-y-3">
            {/* Option 1: Default Folder */}
            <button
              type="button"
              onClick={onChooseDefault}
              className={`w-full text-right p-4 rounded-xl border transition-all flex items-center justify-between group ${
                isDefaultSelected
                  ? 'border-primary/80 bg-blue-50/60 shadow-xs'
                  : 'border-slate-200 hover:border-primary/60 hover:bg-blue-50/40'
              }`}
            >
              <div className="flex items-center gap-3">
                <div className="w-10 h-10 rounded-lg bg-blue-50 text-primary flex items-center justify-center group-hover:scale-105 transition-transform">
                  <FolderCheck className="w-5 h-5" />
                </div>
                <div>
                  <div className="flex items-center gap-2">
                    <p className="font-bold text-slate-800 text-sm">
                      תיקיית ברירת מחדל: &apos;{defaultFolderName}&apos;
                    </p>
                    {isDefaultSelected && (
                      <span className="text-[11px] font-bold text-primary bg-blue-100/70 px-2 py-0.5 rounded-full">
                        נבחר כעת
                      </span>
                    )}
                  </div>
                  <p className="text-xs text-slate-400 mt-0.5">
                    ה{itemTypeLabel} יאורגנו בתיקייה ראשית מסודרת בכונן
                  </p>
                </div>
              </div>
              <span className="text-xs font-semibold text-primary">בחר ←</span>
            </button>

            {/* Option 2: Custom / Subfolder */}
            <button
              type="button"
              onClick={() => setIsCustomMode(true)}
              className={`w-full text-right p-4 rounded-xl border transition-all flex items-center justify-between group ${
                !isDefaultSelected
                  ? 'border-primary/80 bg-blue-50/60 shadow-xs'
                  : 'border-slate-200 hover:border-slate-300 hover:bg-slate-50'
              }`}
            >
              <div className="flex items-center gap-3">
                <div className="w-10 h-10 rounded-lg bg-slate-100 text-slate-600 flex items-center justify-center group-hover:scale-105 transition-transform">
                  <FolderPlus className="w-5 h-5" />
                </div>
                <div>
                  <div className="flex items-center gap-2">
                    <p className="font-bold text-slate-800 text-sm">בחר או צור תיקייה ב-USB</p>
                    {!isDefaultSelected && (
                      <span className="text-[11px] font-bold text-primary bg-blue-100/70 px-2 py-0.5 rounded-full">
                        {currentFolderName}
                      </span>
                    )}
                  </div>
                  <p className="text-xs text-slate-400 mt-0.5">
                    דפדף בתיקיות הכונן, בחר תת-תיקייה או צור תיקייה חדשה
                  </p>
                </div>
              </div>
              <span className="text-xs font-semibold text-slate-500">דפדף ב-USB ←</span>
            </button>
          </div>
        ) : (
          <div className="py-2 space-y-2.5 text-right flex-1 flex flex-col min-h-0">
            {/* Error Message */}
            {errorMessage && (
              <p className="text-xs font-semibold text-rose-600 bg-rose-50 p-2 rounded-lg border border-rose-200 shrink-0">
                {errorMessage}
              </p>
            )}

            {/* Reusable FileExplorer Component */}
            <div className="flex-1 border border-slate-200 rounded-xl overflow-hidden bg-white min-h-[220px] flex flex-col">
              <FileExplorer
                currentPath={currentPath}
                folders={folders}
                files={[]}
                selectedPaths={selectedPaths}
                isLoading={isLoadingFolders}
                onNavigate={(newPath) => loadFolders(newPath, managedRoot)}
                onSelectionChange={setSelectedPaths}
                className="flex-1"
              />
            </div>

            {/* Inline New Folder Form / Toggle */}
            <div className="shrink-0">
              {!isCreatingFolder ? (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setIsCreatingFolder(true)}
                  className="w-full h-8 border-dashed border-slate-300 text-slate-600 hover:text-primary hover:border-primary text-xs flex items-center justify-center gap-1.5"
                >
                  <Plus className="w-3.5 h-3.5" />
                  <span>+ צור תיקייה חדשה במיקום זה</span>
                </Button>
              ) : (
                <form onSubmit={handleCreateFolder} className="flex items-center gap-2 bg-slate-50 p-2 rounded-xl border border-slate-200">
                  <Input
                    value={newFolderName}
                    onChange={(e) => setNewFolderName(e.target.value)}
                    placeholder="שם התיקייה החדשה..."
                    className="h-8 text-xs bg-white border-slate-200 focus:border-primary"
                    autoFocus
                  />
                  <Button
                    type="submit"
                    size="sm"
                    disabled={!newFolderName.trim() || isSubmittingCreate}
                    className="h-8 px-3 text-xs bg-primary text-white font-medium"
                  >
                    {isSubmittingCreate ? <Loader2 className="w-3 h-3 animate-spin" /> : 'צור'}
                  </Button>
                  <Button
                    type="button"
                    size="sm"
                    variant="ghost"
                    onClick={() => {
                      setIsCreatingFolder(false)
                      setNewFolderName('')
                    }}
                    className="h-8 px-2 text-xs text-slate-500"
                  >
                    ביטול
                  </Button>
                </form>
              )}
            </div>

            {/* Custom Mode Actions */}
            <div className="flex items-center gap-2 pt-1 shrink-0">
              <Button
                type="button"
                onClick={handleConfirmSelection}
                className="flex-1 min-h-[44px] bg-primary hover:bg-primary/90 text-white font-semibold text-xs shadow-xs"
              >
                <Check className="w-4 h-4 ml-1.5" />
                <span>
                  {selectedFolderObj
                    ? `העתק לתיקייה המסומנת: '${selectedFolderObj.name}'`
                    : hasSelection
                      ? 'העתק לתיקייה הפתוחה כעת'
                      : 'קבע תיקייה זו כיעד'}
                </span>
              </Button>
              <Button
                type="button"
                variant="outline"
                className="min-h-[44px] border-slate-200 text-xs font-medium"
                onClick={() => setIsCustomMode(false)}
              >
                חזרה
              </Button>
            </div>
          </div>
        )}

        <DialogFooter className="pt-2 shrink-0">
          <Button
            type="button"
            variant="ghost"
            className="w-full min-h-[38px] text-slate-500 hover:text-slate-800 text-xs"
            onClick={onCancel}
          >
            <X className="w-4 h-4 ml-1.5" />
            <span>ביטול</span>
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
