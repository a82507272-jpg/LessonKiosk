import { create } from 'zustand'
import { bridge } from '@/bridge/WebBridgeClient'
import type {
  UsbDriveInfo,
  LessonFile,
  FolderNode,
  CopyProgress,
  CopyJob,
  AppDesignConfig,
} from '@/bridge/bridgeTypes'

export type KioskView = 'idle' | 'main' | 'copy' | 'request' | 'priEtzChaim'

export interface PriEtzChaimStudent {
  id: string
  displayName: string
  lastUpdatedUtc?: string | null
}

export interface CompletedJobSummary {
  status: string
  filesCompleted: number
  filesFailed: number
  totalFiles: number
  destLabel?: string
  errorMessage?: string
  copyMode?: 'download' | 'upload'
}

export interface KioskState {
  // Drives
  connectedDrives: UsbDriveInfo[]
  selectedDrive: UsbDriveInfo | null

  // View Navigation
  currentView: KioskView
  targetFolderOnCopyView: string | null
  priEtzChaimStudent: PriEtzChaimStudent | null

  // Selection
  selectedPaths: Set<string>
  selectedFiles: Map<string, LessonFile>
  selectedFolders: Map<string, FolderNode>
  totalSelectedBytes: number
  selectedFilesCount: number
  selectedFoldersCount: number

  // Protection
  unlockedFolders: Set<string>
  folderPasswords: Map<string, string>

  // Copy State
  isCopying: boolean
  copyMode: 'download' | 'upload'
  activeJobId: string | null
  activeCopyFilePaths: Set<string>
  copyProgress: CopyProgress | null
  isCopyModalOpen: boolean
  isCopyMinimized: boolean
  currentCopyDestFolder: string | null
  currentCopyDestLabel: string | null
  lastCompletedJobSummary: CompletedJobSummary | null

  // Config & System
  appConfig: AppDesignConfig | null
  priEtzChaimLastUpdatedUtc: string | null
  isDevMode: boolean
  internalDrivesActive: boolean

  // Actions
  init: () => () => void
  setDrives: (drives: UsbDriveInfo[]) => void
  setSelectedDrive: (drive: UsbDriveInfo | null) => void
  switchView: (view: KioskView, targetFolderPath?: string) => void
  setPriEtzChaimStudent: (student: PriEtzChaimStudent | null) => void
  setSelectedItems: (
    paths: Set<string>,
    filesMap?: Map<string, LessonFile>,
    foldersMap?: Map<string, FolderNode>,
  ) => void
  clearSelection: () => void
  unlockFolder: (folderPath: string, password?: string) => void
  loadConfig: () => Promise<void>
  refreshPriEtzChaimStatus: () => Promise<void>
  refreshDrives: () => Promise<UsbDriveInfo[]>
  toggleDevDrives: () => Promise<void>
  startCopy: (destFolder?: string, folderLabel?: string) => Promise<boolean>
  appendCopy: (destFolder?: string, folderLabel?: string) => Promise<boolean>
  cancelCopy: () => Promise<boolean>
  submitRequestWithProgress: (params: {
    sourceFilePath: string
    lessonName: string
    studentName: string
    requestedTargetFolderPath?: string
    note?: string
  }) => Promise<boolean>
  minimizeProgress: () => void
  restoreProgress: () => void
  clearCompletedJobSummary: () => void
  setCopyDestination: (destFolder: string | null, label: string | null) => void
  resetSession: () => void
}

let isInitialized = false
let cancelRequestedDuringPrep = false

// Helper to extract relative destination path preserving direct parent folder for an individual file
export function getRelativeDestinationForFile(file: LessonFile): string {
  const normRel = (file.relativePath || '').replace(/\\/g, '/').replace(/^\/+/, '')
  const parts = normRel.split('/').filter(Boolean)
  if (parts.length > 1) {
    const directParent = parts[parts.length - 2]
    return `${directParent}/${file.fileName || parts[parts.length - 1]}`
  }
  return file.fileName || parts[0] || ''
}

function getPasswordForFile(file: LessonFile, folderPasswords: Map<string, string>): string | undefined {
  const normRel = (file.relativePath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
  const parts = normRel.split('/').filter(Boolean)
  if (parts.length > 1) {
    const parentRelPath = parts.slice(0, -1).join('/')
    const directParent = parts[parts.length - 2]
    return folderPasswords.get(parentRelPath) || folderPasswords.get(directParent)
  }
  return folderPasswords.get(normRel)
}

export function isDefaultDestination(
  destFolder?: string | null,
  defaultName: string = 'שיעורים שהועתקו',
): boolean {
  if (!destFolder) return true
  const norm = destFolder.replace(/\\/g, '/').replace(/\/+$/, '').trim()
  if (!norm) return true
  if (norm.toLowerCase() === defaultName.toLowerCase()) return true
  const parts = norm.split('/').filter(Boolean)
  if (parts.length <= 2 && parts[parts.length - 1].toLowerCase() === defaultName.toLowerCase()) {
    return true
  }
  return false
}

// Helper to extract flat list of files from selected folders and direct files
export async function prepareFilesToCopy(
  selectedFolders: Map<string, FolderNode>,
  selectedFiles: Map<string, LessonFile>,
  folderPasswords: Map<string, string>,
  isDefaultDest: boolean = true,
): Promise<Array<{ sourcePath: string; relativeDestinationPath?: string; folderPassword?: string }>> {
  const result: Array<{ sourcePath: string; relativeDestinationPath?: string; folderPassword?: string }> = []

  for (const [folderPath, folderNode] of selectedFolders.entries()) {
    const pwd = folderPasswords.get(folderPath)
    let filesInFolder: LessonFile[] = []
    try {
      filesInFolder = await bridge.send('getFolderFiles', {
        folderPath,
        password: pwd,
        recursive: true,
      })
    } catch (err) {
      console.warn('Failed to query recursive folder files:', err)
      filesInFolder = folderNode.files || []
    }

    const folderBaseName =
      folderNode?.name ||
      folderPath.replace(/\\/g, '/').split('/').filter(Boolean).pop() ||
      ''
    const normFolderPath = folderPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')

    for (const f of filesInFolder) {
      const rawRel = (f.relativePath || '').replace(/\\/g, '/').replace(/^\/+/, '')
      let subRel = rawRel
      if (normFolderPath && rawRel.toLowerCase().startsWith(normFolderPath.toLowerCase() + '/')) {
        subRel = rawRel.substring(normFolderPath.length + 1)
      } else if (normFolderPath && rawRel.toLowerCase() === normFolderPath.toLowerCase()) {
        subRel = f.fileName || rawRel.split('/').pop() || ''
      }
      const relDest = folderBaseName ? `${folderBaseName}/${subRel}` : subRel
      result.push({
        sourcePath: f.fullPath,
        relativeDestinationPath: relDest,
        folderPassword: pwd,
      })
    }
  }

  for (const f of selectedFiles.values()) {
    const relDest = isDefaultDest
      ? getRelativeDestinationForFile(f)
      : (f.fileName || (f.relativePath || '').replace(/\\/g, '/').split('/').filter(Boolean).pop() || '')

    result.push({
      sourcePath: f.fullPath,
      relativeDestinationPath: relDest,
      folderPassword: getPasswordForFile(f, folderPasswords),
    })
  }

  return result
}

export const useKioskStore = create<KioskState>((set, get) => ({
  connectedDrives: [],
  selectedDrive: null,
  currentView: 'idle',
  targetFolderOnCopyView: null,
  priEtzChaimStudent: null,

  selectedPaths: new Set(),
  selectedFiles: new Map(),
  selectedFolders: new Map(),
  totalSelectedBytes: 0,
  selectedFilesCount: 0,
  selectedFoldersCount: 0,

  unlockedFolders: new Set(),
  folderPasswords: new Map(),

  isCopying: false,
  copyMode: 'download',
  activeJobId: null,
  activeCopyFilePaths: new Set(),
  copyProgress: null,
  isCopyModalOpen: false,
  isCopyMinimized: false,
  currentCopyDestFolder: null,
  currentCopyDestLabel: null,
  lastCompletedJobSummary: null,

  appConfig: null,
  priEtzChaimLastUpdatedUtc: null,
  isDevMode: false,
  internalDrivesActive: false,

  init: () => {
    if (isInitialized) return () => {}
    isInitialized = true

    // Initial fetch of config, drives, Pri Etz Chaim status, and system info (dev mode)
    get().loadConfig()
    get().refreshPriEtzChaimStatus()
    get().refreshDrives()
    bridge
      .send('getSystemInfo')
      .then((info) => {
        if (info && typeof info.isDevMode === 'boolean') {
          set({ isDevMode: info.isDevMode })
        }
      })
      .catch(() => {})

    // WebBridge Push Event listeners
    const onUsbConnected = (drive: UsbDriveInfo) => {
      const current = get().connectedDrives
      const exists = current.some((d) => d.driveLetter === drive.driveLetter)
      const nextDrives = exists
        ? current.map((d) => (d.driveLetter === drive.driveLetter ? drive : d))
        : [...current, drive]

      set({
        connectedDrives: nextDrives,
        selectedDrive: get().selectedDrive || drive,
        currentView: get().currentView === 'idle' ? 'main' : get().currentView,
      })
    }

    const onUsbDisconnected = (data: { driveLetter: string }) => {
      const remaining = get().connectedDrives.filter(
        (d) => d.driveLetter.toLowerCase() !== (data?.driveLetter || '').toLowerCase(),
      )
      const wasSelected =
        get().selectedDrive?.driveLetter.toLowerCase() === (data?.driveLetter || '').toLowerCase()

      const nextSelected = wasSelected ? remaining[0] || null : get().selectedDrive

      set({
        connectedDrives: remaining,
        selectedDrive: nextSelected,
      })

      if (wasSelected && get().currentView === 'priEtzChaim') {
        get().resetSession()
        set({ currentView: remaining.length > 0 ? 'main' : 'idle' })
        return
      }

      if (remaining.length === 0) {
        get().resetSession()
        set({ currentView: 'idle' })
      }
    }

    const onDrivesChanged = (drives: UsbDriveInfo[]) => {
      const validDrives = drives || []
      const currentSelected = get().selectedDrive
      const stillSelected = currentSelected
        ? validDrives.find((d) => d.driveLetter === currentSelected.driveLetter) || validDrives[0] || null
        : validDrives[0] || null

      const wasSelectedRemoved =
        Boolean(currentSelected) &&
        !validDrives.some((d) => d.driveLetter.toLowerCase() === currentSelected!.driveLetter.toLowerCase())

      set({
        connectedDrives: validDrives,
        selectedDrive: stillSelected,
      })

      if (wasSelectedRemoved && get().currentView === 'priEtzChaim') {
        get().resetSession()
        set({ currentView: validDrives.length > 0 ? 'main' : 'idle' })
        return
      }

      if (validDrives.length === 0 && get().currentView !== 'idle') {
        get().resetSession()
        set({ currentView: 'idle' })
      } else if (validDrives.length > 0 && get().currentView === 'idle') {
        set({ currentView: 'main' })
      }
    }

    const onCopyProgress = (progress: CopyProgress) => {
      const mode = progress.copyMode || get().copyMode || 'download'
      set({
        copyProgress: progress,
        copyMode: mode,
        isCopying: progress.status === 'Running' || progress.status === 'Queued',
        activeJobId: progress.jobId || get().activeJobId,
      })
    }

    const finishJob = (summary: CompletedJobSummary) => {
      set({
        isCopying: false,
        activeJobId: null,
        isCopyModalOpen: false,
        isCopyMinimized: false,
        lastCompletedJobSummary: summary,
      })
    }

    const onCopyJobCompleted = (job: CopyJob) => {
      const statusLower = (job?.status || '').toLowerCase()
      const total = job?.totalFiles ?? 0
      const completed = job?.filesCompleted ?? 0
      const failed = job?.filesFailed ?? 0

      finishJob({
        status: job?.status || 'Completed',
        copyMode: get().copyMode,
        filesCompleted: completed,
        filesFailed: Math.max(0, failed),
        totalFiles: total,
        destLabel: get().currentCopyDestLabel || 'שיעורים שהועתקו',
        errorMessage: statusLower === 'faulted' ? 'שגיאה בהעתקת קבצים' : undefined,
      })

      // Refresh drives after copy to reflect updated free space
      get().refreshDrives()
    }

    const onDevToggled = (data: { enabled: boolean }) => {
      set({ internalDrivesActive: data.enabled })
      get().refreshDrives()
    }

    const onAdminReturned = () => {
      get().resetSession()
      get().refreshPriEtzChaimStatus()
      set({ currentView: get().connectedDrives.length > 0 ? 'main' : 'idle' })
    }

    bridge.on('usbConnected', onUsbConnected)
    bridge.on('usbDisconnected', onUsbDisconnected)
    bridge.on('drivesChanged', onDrivesChanged)
    bridge.on('copyProgress', onCopyProgress)
    bridge.on('copyJobCompleted', onCopyJobCompleted)
    bridge.on('devInternalDrivesToggled', onDevToggled)
    bridge.on('returnedToKiosk', onAdminReturned)

    return () => {
      bridge.off('usbConnected', onUsbConnected)
      bridge.off('usbDisconnected', onUsbDisconnected)
      bridge.off('drivesChanged', onDrivesChanged)
      bridge.off('copyProgress', onCopyProgress)
      bridge.off('copyJobCompleted', onCopyJobCompleted)
      bridge.off('devInternalDrivesToggled', onDevToggled)
      bridge.off('returnedToKiosk', onAdminReturned)
      isInitialized = false
    }
  },

  setDrives: (drives) => {
    set({
      connectedDrives: drives,
      selectedDrive: get().selectedDrive || drives[0] || null,
    })
  },

  setSelectedDrive: (drive) => set({ selectedDrive: drive }),

  switchView: (view, targetFolderPath) => {
    const leavingPec = get().currentView === 'priEtzChaim' && view !== 'priEtzChaim'
    set({
      currentView: view,
      targetFolderOnCopyView: targetFolderPath || null,
      ...(leavingPec ? { priEtzChaimStudent: null } : {}),
    })
  },

  setPriEtzChaimStudent: (student) => set({ priEtzChaimStudent: student }),

  setSelectedItems: (paths, filesMap, foldersMap) => {
    const fMap = filesMap || get().selectedFiles
    const dMap = foldersMap || get().selectedFolders

    let totalBytes = 0
    fMap.forEach((file) => {
      totalBytes += file.sizeBytes || 0
    })

    set({
      selectedPaths: new Set(paths),
      selectedFiles: new Map(fMap),
      selectedFolders: new Map(dMap),
      totalSelectedBytes: totalBytes,
      selectedFilesCount: fMap.size,
      selectedFoldersCount: dMap.size,
    })
  },

  clearSelection: () => {
    set({
      selectedPaths: new Set(),
      selectedFiles: new Map(),
      selectedFolders: new Map(),
      totalSelectedBytes: 0,
      selectedFilesCount: 0,
      selectedFoldersCount: 0,
    })
  },

  unlockFolder: (folderPath, password) => {
    const norm = (folderPath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
    const unlocked = new Set(get().unlockedFolders).add(norm)
    const pwds = new Map(get().folderPasswords)
    if (password) {
      pwds.set(norm, password)
    }
    set({ unlockedFolders: unlocked, folderPasswords: pwds })
  },

  loadConfig: async () => {
    try {
      const cfg = await bridge.send('getConfig')
      if (cfg) {
        set({ appConfig: cfg })
      }
    } catch (e) {
      console.warn('Failed to load kiosk config:', e)
    }
  },

  refreshPriEtzChaimStatus: async () => {
    try {
      const status = await bridge.send('priEtzChaimGetStatus')
      set({ priEtzChaimLastUpdatedUtc: status?.hasData ? status.lastUpdatedUtc : null })
    } catch {
      // Ignore silently so kiosk startup is unaffected if Pri Etz Chaim isn't ready
    }
  },

  refreshDrives: async () => {
    try {
      const drives = await bridge.send('getConnectedDrives')
      const validDrives = drives || []
      const currentSelected = get().selectedDrive
      const nextSelected = currentSelected
        ? validDrives.find((d) => d.driveLetter === currentSelected.driveLetter) || validDrives[0] || null
        : validDrives[0] || null

      set({
        connectedDrives: validDrives,
        selectedDrive: nextSelected,
      })

      if (validDrives.length > 0 && get().currentView === 'idle') {
        set({ currentView: 'main' })
      }

      return validDrives
    } catch (e) {
      console.warn('Failed to get connected drives:', e)
      return []
    }
  },

  toggleDevDrives: async () => {
    try {
      const res = await bridge.send('devToggleInternalDrives')
      if (res && res.drives) {
        set({
          internalDrivesActive: res.enabled,
          connectedDrives: res.drives,
          selectedDrive: res.drives[0] || null,
        })
        if (res.enabled && res.drives.length > 0 && get().currentView === 'idle') {
          set({ currentView: 'main' })
        }
      }
    } catch (e) {
      console.warn('Failed to toggle dev drives:', e)
    }
  },

  startCopy: async (destFolder, folderLabel) => {
    const { selectedDrive, selectedFiles, selectedFolders, folderPasswords } = get()
    if (!selectedDrive) return false

    cancelRequestedDuringPrep = false

    const destinationFolder = destFolder ?? get().currentCopyDestFolder ?? undefined
    const label = folderLabel ?? get().currentCopyDestLabel ?? 'שיעורים שהועתקו'
    const defaultFolderName = get().appConfig?.destinationFolderName || 'שיעורים שהועתקו'
    const isDefault = isDefaultDestination(destinationFolder, defaultFolderName)

    const filesToCopy = await prepareFilesToCopy(selectedFolders, selectedFiles, folderPasswords, isDefault)
    if (filesToCopy.length === 0) return false

    // If user cancelled while prepareFilesToCopy was executing
    if (cancelRequestedDuringPrep) {
      cancelRequestedDuringPrep = false
      return false
    }

    const passwordsRecord: Record<string, string> = {}
    folderPasswords.forEach((v, k) => {
      passwordsRecord[k] = v
    })

    // Set copying state & open progress modal
    set({
      isCopying: true,
      copyMode: 'download',
      isCopyModalOpen: true,
      isCopyMinimized: false,
      currentCopyDestFolder: destinationFolder || null,
      currentCopyDestLabel: label,
      activeCopyFilePaths: new Set(filesToCopy.map((f) => f.sourcePath.toLowerCase())),
      copyProgress: {
        jobId: '',
        status: 'Queued',
        copyMode: 'download',
        currentFileName: 'מתחיל העתקה...',
        currentFileIndex: 0,
        totalFiles: filesToCopy.length,
        currentFileBytesTransferred: 0,
        currentFileTotalBytes: 0,
        totalBytesTransferred: 0,
        totalBytes: get().totalSelectedBytes,
        percentOverall: 0,
        percentCurrentFile: 0,
        bytesPerSecond: 0,
        estimatedSecondsRemaining: null,
      },
    })

    try {
      const job = await bridge.send('startCopy', {
        targetDrive: selectedDrive.driveLetter,
        destinationFolder,
        files: filesToCopy,
        folderPasswords: passwordsRecord,
      })

      // If user cancelled in the short window right before startCopy returned
      if (cancelRequestedDuringPrep) {
        cancelRequestedDuringPrep = false
        bridge.send('cancelCopy', { jobId: job.jobId }).catch(() => {})
        set({
          isCopying: false,
          activeJobId: null,
          isCopyModalOpen: false,
          isCopyMinimized: false,
          lastCompletedJobSummary: {
            status: 'Cancelled',
            copyMode: 'download',
            filesCompleted: 0,
            filesFailed: 0,
            totalFiles: filesToCopy.length,
            destLabel: label,
          },
        })
        return false
      }

      set({ activeJobId: job.jobId })
      // Clear selection so student can continue browsing
      get().clearSelection()
      return true
    } catch (err) {
      console.error('Failed to start copy:', err)
      set({
        isCopying: false,
        activeJobId: null,
        isCopyModalOpen: false,
        lastCompletedJobSummary: {
          status: 'Faulted',
          filesCompleted: 0,
          filesFailed: filesToCopy.length,
          totalFiles: filesToCopy.length,
          errorMessage: err instanceof Error ? err.message : 'שגיאה בהפעלת העתקה',
        },
      })
      return false
    }
  },

  appendCopy: async (destFolder?: string, folderLabel?: string) => {
    const {
      selectedDrive,
      selectedFiles,
      selectedFolders,
      folderPasswords,
      activeJobId,
      currentCopyDestFolder,
    } = get()
    if (!selectedDrive || !activeJobId) return false

    const targetDest = destFolder !== undefined ? destFolder : (currentCopyDestFolder || undefined)
    const defaultFolderName = get().appConfig?.destinationFolderName || 'שיעורים שהועתקו'
    const isDefault = isDefaultDestination(targetDest, defaultFolderName)

    const filesToCopy = await prepareFilesToCopy(selectedFolders, selectedFiles, folderPasswords, isDefault)
    if (filesToCopy.length === 0) return false

    try {
      await bridge.send('appendCopy', {
        jobId: activeJobId,
        targetDrive: selectedDrive.driveLetter,
        destinationFolder: targetDest,
        files: filesToCopy,
      })

      const activePaths = new Set(get().activeCopyFilePaths)
      filesToCopy.forEach((f) => activePaths.add(f.sourcePath.toLowerCase()))
      set({
        activeCopyFilePaths: activePaths,
        currentCopyDestFolder: targetDest || null,
        currentCopyDestLabel: folderLabel || get().currentCopyDestLabel,
      })

      get().clearSelection()
      return true
    } catch (err) {
      console.error('Failed to append copy:', err)
      return false
    }
  },

  cancelCopy: async () => {
    cancelRequestedDuringPrep = true
    const jobId = get().activeJobId
    if (!jobId) {
      set({
        isCopying: false,
        activeJobId: null,
        isCopyModalOpen: false,
        isCopyMinimized: false,
      })
      return true
    }

    try {
      const res = await bridge.send('cancelCopy', { jobId })
      if (res && res.success) {
        set({
          isCopying: false,
          activeJobId: null,
          isCopyModalOpen: false,
          isCopyMinimized: false,
          lastCompletedJobSummary: {
            status: 'Cancelled',
            copyMode: get().copyMode,
            filesCompleted: get().copyProgress?.currentFileIndex ?? 0,
            filesFailed: 0,
            totalFiles: get().copyProgress?.totalFiles ?? 0,
          },
        })
        return true
      }
      return false
    } catch (err) {
      console.error('Failed to cancel copy:', err)
      return false
    }
  },

  submitRequestWithProgress: async (params) => {
    const effectiveFileName = params.lessonName || params.sourceFilePath.split(/[\\/]/).pop() || 'שיעור חדש'
    set({
      isCopying: true,
      isCopyModalOpen: true,
      isCopyMinimized: false,
      copyMode: 'upload',
      currentCopyDestFolder: params.requestedTargetFolderPath || null,
      currentCopyDestLabel: params.requestedTargetFolderPath || 'תיקיית בקשות',
      activeJobId: null,
      copyProgress: {
        jobId: '',
        status: 'Running',
        copyMode: 'upload',
        currentFileName: effectiveFileName,
        currentFileIndex: 1,
        totalFiles: 1,
        currentFileBytesTransferred: 0,
        currentFileTotalBytes: 0,
        totalBytesTransferred: 0,
        totalBytes: 0,
        percentOverall: 0,
        percentCurrentFile: 0,
        bytesPerSecond: 0,
        estimatedSecondsRemaining: null,
        message: 'מתחיל העלאה למערכת...',
      },
    })

    try {
      await bridge.send('submitRequest', {
        sourceFilePath: params.sourceFilePath,
        lessonName: params.lessonName,
        studentName: params.studentName,
        requestedTargetFolderPath: params.requestedTargetFolderPath,
        note: params.note,
      })

      set({
        isCopying: false,
        activeJobId: null,
        isCopyModalOpen: false,
        isCopyMinimized: false,
        lastCompletedJobSummary: {
          status: 'Completed',
          copyMode: 'upload',
          filesCompleted: 1,
          filesFailed: 0,
          totalFiles: 1,
          destLabel: params.requestedTargetFolderPath || 'שיעורים',
        },
      })
      return true
    } catch (err: unknown) {
      console.error('Failed to submit request:', err)
      set({
        isCopying: false,
        activeJobId: null,
        isCopyModalOpen: false,
        isCopyMinimized: false,
        lastCompletedJobSummary: {
          status: 'Faulted',
          copyMode: 'upload',
          filesCompleted: 0,
          filesFailed: 1,
          totalFiles: 1,
          destLabel: params.requestedTargetFolderPath || 'שיעורים',
          errorMessage: err instanceof Error ? err.message : 'שגיאה בהעלאת השיעור',
        },
      })
      throw err
    }
  },

  minimizeProgress: () => set({ isCopyModalOpen: false, isCopyMinimized: true }),
  restoreProgress: () => set({ isCopyModalOpen: true, isCopyMinimized: false }),
  clearCompletedJobSummary: () => set({ lastCompletedJobSummary: null }),
  setCopyDestination: (destFolder, label) =>
    set({ currentCopyDestFolder: destFolder, currentCopyDestLabel: label }),

  resetSession: () => {
    set({
      selectedPaths: new Set(),
      selectedFiles: new Map(),
      selectedFolders: new Map(),
      totalSelectedBytes: 0,
      selectedFilesCount: 0,
      selectedFoldersCount: 0,
      unlockedFolders: new Set(),
      folderPasswords: new Map(),
      isCopyModalOpen: false,
      targetFolderOnCopyView: null,
      currentCopyDestFolder: null,
      currentCopyDestLabel: null,
      activeCopyFilePaths: new Set(),
      priEtzChaimStudent: null,
    })
  },
}))
