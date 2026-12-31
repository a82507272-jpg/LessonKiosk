import * as React from 'react'
import { ArrowLeft, FolderTree, HardDriveDownload } from 'lucide-react'
import { bridge } from '@/bridge/WebBridgeClient'
import type { FolderNode, LessonFile } from '@/bridge/bridgeTypes'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { FileExplorer } from '@/components/FileExplorer'
import { Button } from '@/components/ui/button'
import { DestChoiceModal } from '@/kiosk/modals/DestChoiceModal'
import { UsbOrganizerModal } from '@/kiosk/modals/UsbOrganizerModal'
import { PriEtzChaimLastUpdated } from '@/kiosk/components/PriEtzChaimLastUpdated'
import { formatCleanHebrewDateForFolder } from '@/components/StatusBar/hebrewDate'
import { formatDriveOptionLabel, formatHebrewSize } from '@/lib/utils'

function formatKbOrMb(bytes: number): string {
  return formatHebrewSize(bytes, 1)
}

export const PriEtzChaimView: React.FC = () => {
  const {
    connectedDrives,
    selectedDrive,
    setSelectedDrive,
    switchView,
    priEtzChaimStudent,
    selectedPaths,
    selectedFiles,
    selectedFolders,
    totalSelectedBytes,
    selectedFilesCount,
    selectedFoldersCount,
    setSelectedItems,
    clearSelection,
    isCopying,
    activeJobId,
    appConfig,
    setCopyDestination,
  } = useKioskStore()

  const [currentPath, setCurrentPath] = React.useState<string>('')
  const [folders, setFolders] = React.useState<FolderNode[]>([])
  const [files, setFiles] = React.useState<LessonFile[]>([])
  const [isLoading, setIsLoading] = React.useState<boolean>(false)
  const [loadError, setLoadError] = React.useState<string | null>(null)
  const [destChoiceOpen, setDestChoiceOpen] = React.useState<boolean>(false)
  const [usbOrganizerOpen, setUsbOrganizerOpen] = React.useState<boolean>(false)

  const managedFolderName = appConfig?.priEtzChaimDestinationFolderName || 'פרי עץ חיים'
  const todayCleanFolder = React.useMemo(() => formatCleanHebrewDateForFolder(new Date()), [])

  const loadFolder = React.useCallback(
    async (subPath: string) => {
      if (!priEtzChaimStudent) return
      setIsLoading(true)
      setLoadError(null)
      try {
        const res = await bridge.send('priEtzChaimBrowse', {
          studentId: priEtzChaimStudent.id,
          path: subPath,
        })
        setCurrentPath(res.currentPath || '')
        setFolders(
          (res.folders || []).map((f) => ({
            name: f.name,
            relativePath: f.path,
            fullPath: f.path,
            isPasswordProtected: false,
            subFolders: [],
            files: [],
            fileCount: 0,
            indexedSizeBytes: f.totalSizeBytes ?? null,
          })),
        )
        setFiles(
          (res.files || []).map((f) => ({
            fileName: f.fileName,
            relativePath: f.relativePath,
            fullPath: f.fullPath,
            sizeBytes: f.sizeBytes,
            fileExtension: f.fileExtension,
            lastModified: f.lastModified,
            formattedDuration: '',
            formattedSize: '',
          })),
        )
      } catch (err) {
        console.error('Failed to browse Pri Etz Chaim folder:', err)
        setLoadError('שגיאה בטעינת תיקיית הקבצים')
        setFolders([])
        setFiles([])
      } finally {
        setIsLoading(false)
      }
    },
    [priEtzChaimStudent],
  )

  React.useEffect(() => {
    clearSelection()
    loadFolder('')
  }, [clearSelection, loadFolder])

  const handleNavigate = (targetPath: string) => {
    clearSelection()
    loadFolder(targetPath)
  }

  const handleSelectionChange = (newSelectedPaths: Set<string>) => {
    const nextFiles = new Map<string, LessonFile>(selectedFiles)
    const nextFolders = new Map<string, FolderNode>(selectedFolders)

    files.forEach((f) => {
      if (newSelectedPaths.has(f.fullPath) || newSelectedPaths.has(f.relativePath) || newSelectedPaths.has(f.fileName)) {
        nextFiles.set(f.fullPath, f)
      } else {
        nextFiles.delete(f.fullPath)
      }
    })

    folders.forEach((d) => {
      const key = d.fullPath || d.relativePath
      if (newSelectedPaths.has(d.fullPath) || newSelectedPaths.has(d.relativePath) || newSelectedPaths.has(d.name)) {
        nextFolders.set(key, d)
      } else {
        nextFolders.delete(d.fullPath)
        nextFolders.delete(d.relativePath)
      }
    })

    setSelectedItems(newSelectedPaths, nextFiles, nextFolders)
  }

  const collectFilesForCopy = async () => {
    if (!priEtzChaimStudent) return []
    const result: Array<{ sourcePath: string; relativeDestinationPath: string }> = []

    for (const [folderPath, folderNode] of selectedFolders.entries()) {
      const folderFiles = await bridge.send('priEtzChaimGetFolderFiles', {
        studentId: priEtzChaimStudent.id,
        folderPath,
      })
      const baseName = folderNode.name || folderPath.split(/[\\/]/).pop() || ''
      const normFolder = folderPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
      for (const f of folderFiles) {
        const rawRel = (f.relativePath || '').replace(/\\/g, '/').replace(/^\/+/, '')
        const subRel =
          normFolder && rawRel.toLowerCase().startsWith(normFolder.toLowerCase() + '/')
            ? rawRel.substring(normFolder.length + 1)
            : f.fileName
        result.push({ sourcePath: f.fullPath, relativeDestinationPath: baseName ? `${baseName}/${subRel}` : subRel })
      }
    }

    for (const f of selectedFiles.values()) {
      result.push({ sourcePath: f.fullPath, relativeDestinationPath: f.fileName })
    }

    return result
  }

  const executeCopy = async (destFolder: string, label: string) => {
    if (!priEtzChaimStudent || !selectedDrive) return
    const filesToCopy = await collectFilesForCopy()
    if (filesToCopy.length === 0) return

    setCopyDestination(destFolder, label)
    useKioskStore.setState({
      isCopying: true,
      copyMode: 'download',
      isCopyModalOpen: true,
      isCopyMinimized: false,
      currentCopyDestFolder: destFolder,
      currentCopyDestLabel: label,
      copyProgress: {
        jobId: activeJobId || '',
        status: 'Queued',
        copyMode: 'download',
        currentFileName: 'מתחיל העתקת מסמכים...',
        currentFileIndex: 0,
        totalFiles: filesToCopy.length,
        currentFileBytesTransferred: 0,
        currentFileTotalBytes: 0,
        totalBytesTransferred: 0,
        totalBytes: totalSelectedBytes,
        percentOverall: 0,
        percentCurrentFile: 0,
        bytesPerSecond: 0,
        estimatedSecondsRemaining: null,
      },
    })

    try {
      const res =
        isCopying && activeJobId
          ? await bridge.send('priEtzChaimAppendCopy', {
              studentId: priEtzChaimStudent.id,
              jobId: activeJobId,
              targetDrive: selectedDrive.driveLetter,
              destinationFolder: destFolder,
              files: filesToCopy,
            })
          : await bridge.send('priEtzChaimStartCopy', {
              studentId: priEtzChaimStudent.id,
              targetDrive: selectedDrive.driveLetter,
              destinationFolder: destFolder,
              files: filesToCopy,
            })
      useKioskStore.setState({ activeJobId: res.jobId })
      clearSelection()
    } catch (err) {
      useKioskStore.setState({
        isCopying: false,
        activeJobId: null,
        isCopyModalOpen: false,
        lastCompletedJobSummary: {
          status: 'Faulted',
          copyMode: 'download',
          filesCompleted: 0,
          filesFailed: filesToCopy.length,
          totalFiles: filesToCopy.length,
          errorMessage: err instanceof Error ? err.message : 'שגיאה בהעתקת המסמכים',
        },
      })
    }
  }

  const hasSelection = selectedPaths.size > 0

  return (
    <div className="flex-1 flex flex-col bg-slate-50 overflow-hidden select-none">
      <header className="min-h-14 px-3 sm:px-4 py-2 bg-white border-b border-slate-200 flex flex-wrap items-center justify-between gap-2 shrink-0 shadow-2xs">
        <div className="flex items-center gap-2 sm:gap-3 min-w-0">
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              clearSelection()
              switchView('main')
            }}
            className="flex items-center gap-1.5 border border-slate-300 bg-white hover:bg-slate-50 text-slate-800 font-bold text-xs sm:text-sm h-9 px-3 rounded-xl shrink-0"
          >
            <ArrowLeft className="w-4 h-4" />
            <span>חזרה</span>
          </Button>
          <div className="min-w-0">
            <h1 className="text-base sm:text-lg font-extrabold text-slate-900 truncate">
              שלום {priEtzChaimStudent?.displayName || 'תלמיד'}
            </h1>
          </div>
        </div>

        <div className="flex items-center gap-2 shrink-0">
          {connectedDrives.length > 1 ? (
            <select
              aria-label="בחר כונן יעד להעתקה"
              value={selectedDrive?.driveLetter || ''}
              onChange={(e) => {
                const target = connectedDrives.find((d) => d.driveLetter === e.target.value)
                if (target) setSelectedDrive(target)
              }}
              className="max-w-[140px] text-xs font-bold text-slate-800 bg-slate-100 border border-slate-300 rounded-lg px-2 py-1"
            >
              {connectedDrives.map((d) => (
                <option key={d.driveLetter} value={d.driveLetter}>
                  {formatDriveOptionLabel(d)}
                </option>
              ))}
            </select>
          ) : (
            <strong className="text-xs text-slate-700 hidden sm:block">
              {selectedDrive ? formatDriveOptionLabel(selectedDrive) : 'לא זוהה'}
            </strong>
          )}
        </div>
      </header>

      <PriEtzChaimLastUpdated
        lastUpdatedUtc={priEtzChaimStudent?.lastUpdatedUtc}
        variant="banner"
      />

      <main className="flex-1 p-2 sm:p-4 overflow-hidden flex flex-col">
        <FileExplorer
          currentPath={currentPath}
          folders={folders}
          files={files}
          selectedPaths={selectedPaths}
          isLoading={isLoading}
          errorMessage={loadError}
          hideDurationColumn={true}
          onNavigate={handleNavigate}
          onSelectionChange={handleSelectionChange}
          className="flex-1"
        />
      </main>

      <footer className="min-h-[72px] bg-white border-t border-slate-200 px-4 sm:px-6 py-2.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 shrink-0 shadow-lg z-10">
        <div className="text-right">
          <span className="text-sm font-bold text-slate-900 block leading-tight">
            {selectedFoldersCount > 0
              ? `${selectedFilesCount} קבצים, ${selectedFoldersCount} תיקיות`
              : `${selectedFilesCount} קבצים נבחרו`}
          </span>
          <span className="text-xs text-slate-500 font-medium block">
            סך הכל: <strong>{formatKbOrMb(totalSelectedBytes)}</strong> • יעד ברירת מחדל: {managedFolderName}/{todayCleanFolder}
          </span>
        </div>

        <div className="flex items-center gap-2 sm:gap-3 w-full sm:w-auto">
          <Button
            type="button"
            variant="outline"
            onClick={() => setUsbOrganizerOpen(true)}
            className="flex-1 sm:flex-initial min-h-[44px] px-3 border-slate-300 font-medium rounded-xl gap-2 text-xs sm:text-sm"
          >
            <FolderTree className="w-4 h-4 text-primary shrink-0" />
            <span>ארגן ב-USB</span>
          </Button>
          <Button
            type="button"
            disabled={!hasSelection}
            onClick={() => setDestChoiceOpen(true)}
            className="flex-[2] sm:flex-initial min-h-[44px] px-6 text-sm font-bold rounded-xl bg-amber-600 hover:bg-amber-700 text-white gap-2"
          >
            <HardDriveDownload className="w-5 h-5 shrink-0" />
            <span>העתק מסמכים ל-USB</span>
          </Button>
        </div>
      </footer>

      <DestChoiceModal
        open={destChoiceOpen}
        driveLetter={selectedDrive?.driveLetter || connectedDrives[0]?.driveLetter || ''}
        connectedDrives={connectedDrives}
        onSelectDrive={setSelectedDrive}
        defaultFolderName={`${managedFolderName}/${todayCleanFolder}`}
        scope="priEtzChaim"
        itemTypeLabel="מסמכים"
        hasSelection={hasSelection}
        onChooseDefault={() => {
          setDestChoiceOpen(false)
          const driveRoot = (selectedDrive?.driveLetter || connectedDrives[0]?.driveLetter || '').replace(/[\\/]+$/, '')
          const fullDest = `${driveRoot}\\${managedFolderName}\\${todayCleanFolder}`
          void executeCopy(fullDest, `${managedFolderName}/${todayCleanFolder}`)
        }}
        onChooseCustom={(customFolderPath, label) => {
          setDestChoiceOpen(false)
          void executeCopy(customFolderPath, label || customFolderPath.split(/[\\/]/).pop() || customFolderPath)
        }}
        onCancel={() => setDestChoiceOpen(false)}
      />

      <UsbOrganizerModal
        open={usbOrganizerOpen}
        driveLetter={selectedDrive?.driveLetter || connectedDrives[0]?.driveLetter || ''}
        connectedDrives={connectedDrives}
        onSelectDrive={setSelectedDrive}
        defaultFolderName={managedFolderName}
        scope="priEtzChaim"
        itemTypeLabel="מסמכים"
        onClose={() => setUsbOrganizerOpen(false)}
      />
    </div>
  )
}
