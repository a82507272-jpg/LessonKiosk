import * as React from 'react'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'
import type { FolderNode, LessonFile } from '@/bridge/bridgeTypes'
import { FileExplorer } from '@/components/FileExplorer'
import { Button } from '@/components/ui/button'
import { DestChoiceModal } from '@/kiosk/modals/DestChoiceModal'
import { UsbOrganizerModal } from '@/kiosk/modals/UsbOrganizerModal'
import {
  ArrowLeft,
  HardDriveDownload,
  PlusCircle,
  AlertOctagon,
  FolderTree,
} from 'lucide-react'
import { formatDriveOptionLabel } from '@/lib/utils'

export interface CopyViewProps {
  onFolderPasswordRequired: (folder: FolderNode) => Promise<boolean>
}

export const CopyView: React.FC<CopyViewProps> = ({ onFolderPasswordRequired }) => {
  const {
    connectedDrives,
    selectedDrive,
    setSelectedDrive,
    switchView,
    targetFolderOnCopyView,
    selectedPaths,
    selectedFiles,
    selectedFolders,
    totalSelectedBytes,
    selectedFilesCount,
    selectedFoldersCount,
    setSelectedItems,
    clearSelection,
    unlockedFolders,
    folderPasswords,
    isCopying,
    startCopy,
    appendCopy,
    setCopyDestination,
    currentCopyDestLabel,
    appConfig,
  } = useKioskStore()

  const [currentPath, setCurrentPath] = React.useState<string>(targetFolderOnCopyView || '')
  const [folders, setFolders] = React.useState<FolderNode[]>([])
  const [files, setFiles] = React.useState<LessonFile[]>([])
  const [isLoading, setIsLoading] = React.useState<boolean>(false)
  const [loadError, setLoadError] = React.useState<string | null>(null)
  const [destChoiceOpen, setDestChoiceOpen] = React.useState<boolean>(false)
  const [usbOrganizerOpen, setUsbOrganizerOpen] = React.useState<boolean>(false)

  const reqCounterRef = React.useRef(0)

  const findFolderPassword = React.useCallback(
    (targetPath: string): string | undefined => {
      let norm = targetPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
      while (norm) {
        const pwd = folderPasswords.get(norm)
        if (pwd) return pwd
        const idx = norm.lastIndexOf('/')
        if (idx < 0) break
        norm = norm.substring(0, idx)
      }
      return undefined
    },
    [folderPasswords],
  )

  // Direct load single folder without recursion
  const loadFolder = React.useCallback(async (targetPath: string) => {
    const reqId = ++reqCounterRef.current
    setIsLoading(true)
    setLoadError(null)
    try {
      const password = findFolderPassword(targetPath)
      const res = await bridge.send('browseFolder', {
        path: targetPath,
        mode: 'both',
        ...(password ? { password } : {}),
      })

      if (reqId !== reqCounterRef.current) return

      if (res) {
        setCurrentPath(res.currentPath || targetPath)
        const mappedFolders: FolderNode[] = (res.folders || []).map((f) => ({
          name: f.name,
          relativePath: f.path,
          fullPath: f.path,
          isPasswordProtected: f.isProtected,
          subFolders: [],
          files: [],
          fileCount: f.totalFileCount ?? 0,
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
          formattedSize: '',
        }))

        setFolders(mappedFolders)
        setFiles(mappedFiles)

        const missingDurationPaths = mappedFiles
          .filter((f) => !f.formattedDuration || f.formattedDuration === '--')
          .map((f) => f.relativePath)
        if (missingDurationPaths.length > 0) {
          bridge
            .send('getAudioDurations', { paths: missingDurationPaths })
            .then((durRes) => {
              if (reqId !== reqCounterRef.current || !durRes?.durations) return
              setFiles((prev) =>
                prev.map((file) => {
                  const d = durRes.durations[file.relativePath]
                  return d ? { ...file, formattedDuration: d } : file
                }),
              )
            })
            .catch(() => {})
        }
      }
    } catch (err) {
      if (reqId === reqCounterRef.current) {
        console.error('Error loading folder directly:', err)
        setLoadError('שגיאה בטעינת תוכן התיקייה')
        setFolders([])
        setFiles([])
      }
    } finally {
      if (reqId === reqCounterRef.current) {
        setIsLoading(false)
      }
    }
  }, [findFolderPassword])

  const handleNavigate = (targetPath: string) => {
    clearSelection()
    loadFolder(targetPath)
  }

  React.useEffect(() => {
    loadFolder(targetFolderOnCopyView || '')
  }, [loadFolder, targetFolderOnCopyView])

  // Handle selection change from FileExplorer
  const handleSelectionChange = (newSelectedPaths: Set<string>) => {
    const nextFiles = new Map<string, LessonFile>(selectedFiles)
    const nextFolders = new Map<string, FolderNode>(selectedFolders)

    // Check newly added paths from current view
    files.forEach((f) => {
      const isSelected =
        newSelectedPaths.has(f.fullPath) ||
        (f.relativePath && newSelectedPaths.has(f.relativePath)) ||
        newSelectedPaths.has(f.fileName)

      if (isSelected) {
        nextFiles.set(f.fullPath, f)
      } else {
        nextFiles.delete(f.fullPath)
      }
    })

    folders.forEach((d) => {
      const isSelected =
        newSelectedPaths.has(d.fullPath) ||
        (d.relativePath && newSelectedPaths.has(d.relativePath)) ||
        newSelectedPaths.has(d.name)

      const folderKey = d.fullPath || d.relativePath
      if (isSelected) {
        nextFolders.set(folderKey, d)
      } else {
        nextFolders.delete(d.fullPath)
        if (d.relativePath) nextFolders.delete(d.relativePath)
      }
    })

    setSelectedItems(newSelectedPaths, nextFiles, nextFolders)
  }

  // USB Capacity calculations
  const availableBytes =
    selectedDrive?.availableFreeSpaceBytes || selectedDrive?.totalFreeSpaceBytes || 0

  const isSpaceExceeded = availableBytes > 0 && totalSelectedBytes > availableBytes
  const excessBytes = totalSelectedBytes - availableBytes
  const excessMb = Math.round(excessBytes / (1024 * 1024))
  const remainingAfterCopyGb = (
    Math.max(0, availableBytes - totalSelectedBytes) /
    (1024 * 1024 * 1024)
  ).toFixed(1)

  const selectedMb = (totalSelectedBytes / (1024 * 1024)).toFixed(0)
  const hasSelection = selectedPaths.size > 0

  const handleStartCopyClick = () => {
    if (!hasSelection || isSpaceExceeded) return
    setDestChoiceOpen(true)
  }

  const handleChooseDefaultDest = async () => {
    setDestChoiceOpen(false)
    const defaultLabel = appConfig?.destinationFolderName || 'שיעורים שהועתקו'
    setCopyDestination(null, defaultLabel)
    if (hasSelection) {
      if (isCopying) {
        await appendCopy(undefined, defaultLabel)
      } else {
        await startCopy(undefined, defaultLabel)
      }
    }
  }

  const handleChooseCustomDest = async (customFolderPath: string, label?: string) => {
    setDestChoiceOpen(false)
    const effectiveLabel = label || customFolderPath.split(/[\\/]/).pop() || customFolderPath
    setCopyDestination(customFolderPath, effectiveLabel)
    if (hasSelection) {
      if (isCopying) {
        await appendCopy(customFolderPath, effectiveLabel)
      } else {
        await startCopy(customFolderPath, effectiveLabel)
      }
    }
  }

  return (
    <div className="flex-1 flex flex-col bg-slate-50 overflow-hidden select-none">
      {/* Top Bar with Back Button */}
      <header className="h-14 px-3 sm:px-4 bg-white border-b border-slate-200 flex items-center justify-between gap-2 shrink-0 shadow-2xs min-w-0">
        <div className="flex items-center gap-2 sm:gap-3 min-w-0">
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              clearSelection()
              switchView('main')
            }}
            className="flex items-center gap-1.5 border border-slate-300 bg-white hover:bg-slate-50 hover:border-slate-400 active:bg-slate-100 text-slate-800 font-bold text-xs sm:text-sm h-9 px-3 rounded-xl shadow-2xs transition-all shrink-0 active:scale-95 cursor-pointer"
          >
            <ArrowLeft className="w-4 h-4" />
            <span className="hidden sm:inline">חזרה לתפריט ראשי</span>
            <span className="sm:hidden">חזרה</span>
          </Button>

          <div className="h-4 w-px bg-slate-200 shrink-0" />

          <span
            className="text-xs font-bold text-slate-500 truncate max-w-[120px] sm:max-w-xs"
            title={`מאגר השיעורים > ${currentPath || 'ראשי'}`}
          >
            מאגר השיעורים &gt; {currentPath || 'ראשי'}
          </span>
        </div>

        <div className="flex items-center gap-1.5 sm:gap-2 text-xs text-slate-500 font-medium shrink-0 min-w-0">
          <span className="hidden sm:inline">כונן יעד:</span>
          {connectedDrives.length > 1 ? (
            <select
              aria-label="בחר כונן יעד להעתקה"
              value={selectedDrive?.driveLetter || ''}
              onChange={(e) => {
                const target = connectedDrives.find((d) => d.driveLetter === e.target.value)
                if (target) setSelectedDrive(target)
              }}
              className="max-w-[140px] sm:max-w-[220px] truncate text-xs font-bold text-slate-800 bg-slate-100 hover:bg-slate-200 border border-slate-300 rounded-lg px-2 py-1 transition-colors cursor-pointer"
            >
              {connectedDrives.map((d) => (
                <option key={d.driveLetter} value={d.driveLetter}>
                  {formatDriveOptionLabel(d)}
                </option>
              ))}
            </select>
          ) : (
            <strong
              className="text-slate-800 font-bold max-w-[140px] sm:max-w-[220px] truncate block"
              title={selectedDrive ? formatDriveOptionLabel(selectedDrive) : 'לא זוהה'}
            >
              {selectedDrive ? formatDriveOptionLabel(selectedDrive) : 'לא זוהה'}
            </strong>
          )}
        </div>
      </header>

      {/* Main File Explorer Container */}
      <main className="flex-1 p-2 sm:p-4 overflow-hidden flex flex-col">
        <FileExplorer
          currentPath={currentPath}
          folders={folders}
          files={files}
          selectedPaths={selectedPaths}
          isLoading={isLoading}
          errorMessage={loadError}
          unlockedFolders={unlockedFolders}
          onNavigate={handleNavigate}
          onSelectionChange={handleSelectionChange}
          onFolderPasswordRequired={onFolderPasswordRequired}
          className="flex-1"
        />
      </main>

      {/* Bottom Sticky Action Bar */}
      <footer className="min-h-[72px] h-auto bg-white border-t border-slate-200 px-4 sm:px-6 py-2.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 shrink-0 shadow-lg z-10">
        {/* Selection Stats */}
        <div className="flex items-center justify-between sm:justify-start gap-4 sm:gap-6 w-full sm:w-auto">
          <div className="text-right">
            <span className="text-sm font-bold text-slate-900 block leading-tight">
              {selectedFoldersCount > 0
                ? `${selectedFilesCount} קבצים, ${selectedFoldersCount} תיקיות`
                : `${selectedFilesCount} קבצים נבחרו`}
            </span>
            <span className="text-xs text-slate-500 font-medium block">
              סך הכל: <strong>{selectedMb} מ&quot;ב</strong>
            </span>
          </div>

          <div className="h-7 w-px bg-slate-200" />

          {/* USB Storage Free Space Status */}
          <div className="text-right">
            {isSpaceExceeded ? (
              <div className="flex items-center gap-1.5 text-xs font-bold text-rose-600 bg-rose-50 px-2.5 py-1 rounded-xl border border-rose-200 animate-pulse">
                <AlertOctagon className="w-4 h-4 shrink-0" />
                <span>חריגה משטח פנוי! חסרים כ-{excessMb} מ&quot;ב</span>
              </div>
            ) : availableBytes > 0 ? (
              <div>
                <span className="text-xs font-bold text-emerald-700 block leading-tight">
                  פנוי ב-USB: {(availableBytes / (1024 * 1024 * 1024)).toFixed(1)} ג&quot;ב
                </span>
                <span className="text-[11px] text-slate-400 font-medium block">
                  יישארו כ-{remainingAfterCopyGb} ג&quot;ב לאחר העתקה
                </span>
              </div>
            ) : null}
          </div>
        </div>

        {/* Buttons: Organize in USB & Start/Append Copy */}
        <div className="flex items-center gap-2 sm:gap-3 w-full sm:w-auto">
          <Button
            type="button"
            variant="outline"
            onClick={() => setUsbOrganizerOpen(true)}
            className="flex-1 sm:flex-initial min-h-[44px] px-3 sm:px-4 border-slate-300 font-medium rounded-xl flex items-center justify-center gap-2 text-xs sm:text-sm text-slate-700 hover:bg-slate-100"
          >
            <FolderTree className="w-4 h-4 text-primary shrink-0" />
            <span>ארגן ב-USB</span>
          </Button>

          <Button
            type="button"
            disabled={!hasSelection || isSpaceExceeded}
            onClick={handleStartCopyClick}
            className={`flex-[2] sm:flex-initial min-h-[44px] px-4 sm:px-8 text-sm sm:text-base font-bold rounded-xl shadow-md transition-all flex items-center justify-center gap-2 ${
              isCopying
                ? 'bg-emerald-600 hover:bg-emerald-700 text-white'
                : 'bg-primary hover:bg-primary/90 text-white'
            }`}
          >
            {isCopying ? (
              <>
                <PlusCircle className="w-5 h-5 shrink-0" />
                <span>+ הוסף להעתקה</span>
              </>
            ) : (
              <>
                <HardDriveDownload className="w-5 h-5 shrink-0" />
                <span>העתק שיעורים ל-USB</span>
              </>
            )}
          </Button>
        </div>
      </footer>

      {/* Destination Choice Modal */}
      <DestChoiceModal
        open={destChoiceOpen}
        driveLetter={selectedDrive?.driveLetter || connectedDrives[0]?.driveLetter || ''}
        connectedDrives={connectedDrives}
        onSelectDrive={setSelectedDrive}
        defaultFolderName={appConfig?.destinationFolderName || 'שיעורים שהועתקו'}
        currentFolderName={currentCopyDestLabel}
        hasSelection={hasSelection}
        onChooseDefault={handleChooseDefaultDest}
        onChooseCustom={handleChooseCustomDest}
        onCancel={() => setDestChoiceOpen(false)}
      />

      {/* USB Organizer Modal */}
      <UsbOrganizerModal
        open={usbOrganizerOpen}
        driveLetter={selectedDrive?.driveLetter || connectedDrives[0]?.driveLetter || ''}
        connectedDrives={connectedDrives}
        onSelectDrive={setSelectedDrive}
        defaultFolderName={appConfig?.destinationFolderName || 'שיעורים שהועתקו'}
        onClose={() => setUsbOrganizerOpen(false)}
      />
    </div>
  )
}
