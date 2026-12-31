import {
  BridgeError,
} from './WebBridgeClient'
import type {
  ActionName,
  AppDesignConfig,
  CommandPayloads,
  CommandReturns,
  CopyJob,
  EventName,
  EventPayloads,
  FolderNode,
  LessonFile,
  LogEntry,
  PendingRequest,
  UsbDriveInfo,
} from './bridgeTypes'

type MockEventDispatcher = <E extends EventName>(event: E, data: EventPayloads[E]) => void

let internalDrivesEnabled = false
const activeJobs = new Map<string, CopyJob>()

const defaultUsbDrive: UsbDriveInfo = {
  driveLetter: 'E:\\',
  volumeLabel: 'SanDisk',
  totalSizeBytes: 32_000_000_000,
  totalFreeSpaceBytes: 15_400_000_000,
  availableFreeSpaceBytes: 15_400_000_000,
  driveFormat: 'FAT32',
  isReady: true,
  displayName: 'SanDisk (E:) - 14.3 GB פנוי מתוך 29.8 GB',
  formattedAvailableSpace: '14.3 GB',
  formattedTotalSize: '29.8 GB',
}

const internalDrive: UsbDriveInfo = {
  driveLetter: 'C:\\',
  volumeLabel: 'Local Disk (DEV)',
  totalSizeBytes: 500_000_000_000,
  totalFreeSpaceBytes: 210_000_000_000,
  availableFreeSpaceBytes: 210_000_000_000,
  driveFormat: 'NTFS',
  isReady: true,
  displayName: 'כונן פנימי מדומה (C:)',
  formattedAvailableSpace: '195 GB',
  formattedTotalSize: '465 GB',
}

const mockFiles: LessonFile[] = [
  {
    fileName: '01-שיעור-פתיחה-בבא-קמא.mp3',
    relativePath: 'עיון/בבא קמא/01-שיעור-פתיחה-בבא-קמא.mp3',
    fullPath: 'C:\\Lessons\\עיון\\בבא קמא\\01-שיעור-פתיחה-בבא-קמא.mp3',
    sizeBytes: 18_500_000,
    fileExtension: '.mp3',
    lastModified: '2026-09-10T10:00:00Z',
    duration: '42:15',
    formattedDuration: '42:15',
    formattedSize: '17.6 MB',
  },
  {
    fileName: '02-דיני-ארבעה-אבות-נזיקין.mp3',
    relativePath: 'עיון/בבא קמא/02-דיני-ארבעה-אבות-נזיקין.mp3',
    fullPath: 'C:\\Lessons\\עיון\\בבא קמא\\02-דיני-ארבעה-אבות-נזיקין.mp3',
    sizeBytes: 22_100_000,
    fileExtension: '.mp3',
    lastModified: '2026-09-12T11:30:00Z',
    duration: '50:40',
    formattedDuration: '50:40',
    formattedSize: '21.1 MB',
  },
  {
    fileName: '01-הלכות-שבת-מבוא.mp3',
    relativePath: 'הלכה/שבת/01-הלכות-שבת-מבוא.mp3',
    fullPath: 'C:\\Lessons\\הלכה\\שבת\\01-הלכות-שבת-מבוא.mp3',
    sizeBytes: 15_200_000,
    fileExtension: '.mp3',
    lastModified: '2026-09-15T09:00:00Z',
    duration: '35:10',
    formattedDuration: '35:10',
    formattedSize: '14.5 MB',
  },
]

const mockFolderTree: FolderNode = {
  name: 'שיעורים',
  relativePath: '',
  fullPath: 'C:\\Lessons',
  isPasswordProtected: false,
  fileCount: 3,
  files: [],
  subFolders: [
    {
      name: 'עיון',
      relativePath: 'עיון',
      fullPath: 'C:\\Lessons\\עיון',
      isPasswordProtected: false,
      fileCount: 2,
      files: [],
      subFolders: [
        {
          name: 'בבא קמא',
          relativePath: 'עיון/בבא קמא',
          fullPath: 'C:\\Lessons\\עיון\\בבא קמא',
          isPasswordProtected: false,
          fileCount: 2,
          files: mockFiles.slice(0, 2),
          subFolders: [],
        },
      ],
    },
    {
      name: 'הלכה',
      relativePath: 'הלכה',
      fullPath: 'C:\\Lessons\\הלכה',
      isPasswordProtected: false,
      fileCount: 1,
      files: [],
      subFolders: [
        {
          name: 'שבת',
          relativePath: 'הלכה/שבת',
          fullPath: 'C:\\Lessons\\הלכה\\שבת',
          isPasswordProtected: false,
          fileCount: 1,
          files: [mockFiles[2]],
          subFolders: [],
        },
      ],
    },
    {
      name: 'שיעורים למתקדמים (מוגן)',
      relativePath: 'מוגן',
      fullPath: 'C:\\Lessons\\מוגן',
      isPasswordProtected: true,
      fileCount: 0,
      files: [],
      subFolders: [],
    },
  ],
}

let mockConfig: AppDesignConfig = {
  studioName: 'ישיבת בית יוסף',
  idlePromptText: 'חבר דיסק-און-קי לתחילת העתקה',
  copyButtonText: 'העתק שיעורים ל-USB',
  requestButtonText: 'הגשת שיעור חדש מעמדתך',
  primaryColor: '#2563EB',
  backgroundColor: '#0F172A',
  textColor: '#F8FAFC',
  logoPath: '/assets/logo.svg',
  backgroundImagePath: '',
  enableAnimations: true,
  noiseReductionFolders: ['קבצים זמניים'],
  destinationFolderName: 'שיעורי תורה',
  lessonsRootPath: 'C:\\Lessons',
  customTexts: {},
  blockProtectedFoldersAccess: false,
  protectedFoldersBlockedMessage: 'הגישה לתיקייה זו מוגבלת ע"י הנהלת המוסד',
  idleAnnouncementEnabled: true,
  idleAnnouncementTitle: 'הודעת הנהלה',
  idleAnnouncementType: 'text',
  idleAnnouncementContent: 'ברוכים הבאים לעמדת שיעורי התורה. נא לשמור על הסדר והציוד.',
  idleAnnouncementFileName: '',
  idleAnnouncementAutoScroll: true,
  idleAnnouncementScrollSpeed: 40,
}

const mockRequests: PendingRequest[] = [
  {
    id: 'req_demo_1',
    studentName: 'ישראל ישראלי',
    lessonName: 'חבורה בעניין קניינים',
    note: 'שיעור שנמסר בישיבה ביום ה׳',
    requestedTargetFolderPath: 'עיון/בבא קמא',
    originalFileName: 'שיעור_קניינים.mp3',
    pendingFilePath: 'C:\\Lessons\\pending\\req_demo_1.mp3',
    fileSizeBytes: 14_200_000,
    submittedAt: new Date(Date.now() - 3600_000 * 24).toISOString(),
    status: 'Pending',
    audioUrl: '',
  },
]

const mockLogs: LogEntry[] = [
  {
    id: 'log_1',
    timestamp: new Date().toISOString(),
    category: 'System',
    severity: 'Info',
    action: 'KioskStarted',
    message: 'עמדת שמעתא הופעלה בהצלחה (Mock)',
    details: {},
  },
]

export async function handleMockCommand<A extends ActionName>(
  action: A,
  payload: CommandPayloads[A] | undefined,
  dispatchMockEvent: MockEventDispatcher,
): Promise<CommandReturns[A]> {
  // Artificial UI response delay (30-80ms) for realistic rendering behavior
  await new Promise((r) => setTimeout(r, 40))

  switch (action) {
    // Group 1: USB & Dev
    case 'getConnectedDrives': {
      const drives = [defaultUsbDrive]
      if (internalDrivesEnabled) drives.push(internalDrive)
      return drives as CommandReturns[A]
    }
    case 'devToggleInternalDrives': {
      internalDrivesEnabled = !internalDrivesEnabled
      const drives = [defaultUsbDrive]
      if (internalDrivesEnabled) drives.push(internalDrive)
      dispatchMockEvent('devInternalDrivesToggled', { enabled: internalDrivesEnabled })
      dispatchMockEvent('drivesChanged', drives)
      return {
        success: true,
        enabled: internalDrivesEnabled,
        drives,
      } as CommandReturns[A]
    }

    // Group 2: File Explorer & Search
    case 'getFolderTree': {
      return mockFolderTree as CommandReturns[A]
    }
    case 'getFolderFiles': {
      const p = payload as CommandPayloads['getFolderFiles']
      if (p.folderPath.includes('מוגן') && p.password !== '1234') {
        throw new BridgeError('סיסמת תיקייה שגויה או חסרה', 'UnauthorizedFolderAccess')
      }
      return mockFiles as CommandReturns[A]
    }
    case 'browseFolder': {
      const p = payload as CommandPayloads['browseFolder']
      const includeFiles = p?.mode !== 'folder'
      return {
        currentPath: p.path,
        isProtected: p.path.includes('מוגן'),
        folders: [
          { name: 'שיעורי הלכה', path: `${p.path}/שיעורי הלכה`, isProtected: false, subFolderCount: 0 },
          { name: 'הרב יוסף', path: `${p.path}/הרב יוסף`, isProtected: false, subFolderCount: 0 },
        ],
        files: includeFiles
          ? mockFiles.map((f) => ({
              fileName: f.fileName,
              relativePath: f.relativePath,
              fullPath: f.fullPath,
              sizeBytes: f.sizeBytes,
              fileExtension: f.fileExtension,
              lastModified: f.lastModified,
              duration: f.duration || '--',
            }))
          : [],
      } as CommandReturns[A]
    }
    case 'getAudioDurations': {
      const p = payload as CommandPayloads['getAudioDurations']
      const durations: Record<string, string> = {}
      for (const path of p?.paths || []) {
        durations[path] = '42:15'
      }
      return { durations } as CommandReturns[A]
    }
    case 'searchFolderTree': {
      const p = payload as CommandPayloads['searchFolderTree']
      const q = (p?.query || '').trim().toLowerCase()
      const files = mockFiles.filter((f) => f.fileName.toLowerCase().includes(q))
      return {
        files,
        folders: [{ name: 'עיון', relativePath: 'עיון', fullPath: 'C:\\Lessons\\עיון', fileCount: 2 }],
      } as CommandReturns[A]
    }
    case 'createFolder':
    case 'renameEntry':
    case 'deleteEntry':
      return { success: true } as CommandReturns[A]
    case 'resolveUsbDestination': {
      const p = payload as CommandPayloads['resolveUsbDestination']
      const folderName = p.scope === 'priEtzChaim' ? 'פרי עץ חיים' : 'שיעורי תורה'
      return { destinationPath: `${p.driveLetter}${folderName}` } as CommandReturns[A]
    }

    // Group 3: Passwords & Protection
    case 'verifyFolderPassword': {
      const p = payload as CommandPayloads['verifyFolderPassword']
      return { isValid: p?.password === '1234' } as CommandReturns[A]
    }
    case 'verifyContentPassword':
    case 'verifyAdminPassword': {
      const p = payload as { password?: string }
      return { isValid: p?.password === '1234' } as CommandReturns[A]
    }
    case 'changeContentPassword':
    case 'setFolderPassword':
    case 'removeFolderPassword':
    case 'changeAdminPassword':
      return { success: true } as CommandReturns[A]
    case 'changePriEtzChaimPassword': {
      const p = payload as CommandPayloads['changePriEtzChaimPassword']
      return { success: true, hasPassword: Boolean(p?.newPassword?.trim()) } as CommandReturns[A]
    }

    // Group 4: Copy Engine
    case 'startCopy':
    case 'appendCopy':
    case 'startCopyFolder': {
      const jobId = `job_${Date.now()}`
      const totalBytes = 55_000_000
      const totalFiles = 3
      const newJob: CopyJob = {
        id: jobId,
        targetDrive: 'E:\\',
        items: [],
        status: 'Running',
        totalBytes,
        bytesTransferred: 0,
        totalFiles,
        filesCompleted: 0,
        filesFailed: 0,
        filesSkipped: 0,
      }
      activeJobs.set(jobId, newJob)

      // Background progress simulation
      let transferred = 0
      const interval = setInterval(() => {
        transferred += 11_000_000
        const percent = Math.min(100, Math.round((transferred / totalBytes) * 100))
        dispatchMockEvent('copyProgress', {
          jobId,
          status: percent >= 100 ? 'Completed' : 'Running',
          currentFileName: '01-שיעור-פתיחה-בבא-קמא.mp3',
          currentFileIndex: 1,
          totalFiles,
          currentFileBytesTransferred: transferred,
          currentFileTotalBytes: totalBytes,
          totalBytesTransferred: transferred,
          totalBytes,
          percentOverall: percent,
          percentCurrentFile: percent,
          bytesPerSecond: 15_000_000,
          estimatedSecondsRemaining: percent >= 100 ? 0 : 3,
        })

        if (percent >= 100) {
          clearInterval(interval)
          newJob.status = 'Completed'
          newJob.bytesTransferred = totalBytes
          newJob.filesCompleted = totalFiles
          dispatchMockEvent('copyJobCompleted', newJob)
        }
      }, 300)

      return {
        jobId,
        status: 'Running',
        totalFiles,
        totalBytes,
        addedCount: action === 'appendCopy' ? 1 : undefined,
      } as CommandReturns[A]
    }
    case 'cancelCopy': {
      const p = payload as CommandPayloads['cancelCopy']
      const job = activeJobs.get(p.jobId)
      if (job) {
        job.status = 'Cancelled'
        dispatchMockEvent('copyJobCompleted', job)
      }
      return { success: true } as CommandReturns[A]
    }
    case 'getActiveJobs':
      return Array.from(activeJobs.values()) as CommandReturns[A]

    // Group 5: Requests
    case 'submitRequest': {
      const p = payload as CommandPayloads['submitRequest']
      const reqId = `req_${Date.now()}`
      const totalBytes = 25_000_000
      const effectiveName = p.lessonName || p.sourceFilePath.split(/[\\/]/).pop() || 'שיעור חדש'

      // Background upload progress simulation
      let transferred = 0
      for (let i = 1; i <= 3; i++) {
        transferred = Math.min(totalBytes, Math.round((i / 3) * totalBytes))
        const pct = Math.round((transferred / totalBytes) * 100)
        dispatchMockEvent('copyProgress', {
          jobId: reqId,
          status: pct >= 100 ? 'Completed' : 'Running',
          copyMode: 'upload',
          currentFileName: effectiveName,
          currentFileIndex: 1,
          totalFiles: 1,
          currentFileBytesTransferred: transferred,
          currentFileTotalBytes: totalBytes,
          totalBytesTransferred: transferred,
          totalBytes,
          percentOverall: pct,
          percentCurrentFile: pct,
          bytesPerSecond: 18_000_000,
          estimatedSecondsRemaining: pct >= 100 ? 0 : 2,
        })
        await new Promise((r) => setTimeout(r, 120))
      }

      const req: PendingRequest = {
        id: reqId,
        studentName: p.studentName,
        lessonName: effectiveName,
        note: p.note,
        requestedTargetFolderPath: p.requestedTargetFolderPath,
        originalFileName: p.sourceFilePath.split(/[\\/]/).pop() || 'lesson.mp3',
        pendingFilePath: `C:\\Lessons\\pending\\${Date.now()}.mp3`,
        fileSizeBytes: totalBytes,
        submittedAt: new Date().toISOString(),
        status: 'Pending',
        audioUrl: '',
      }
      mockRequests.push(req)
      return req as CommandReturns[A]
    }
    case 'getPendingRequests':
      return mockRequests.filter((r) => r.status === 'Pending') as CommandReturns[A]
    case 'getAllRequests':
      return [...mockRequests] as CommandReturns[A]
    case 'approveRequest': {
      const p = payload as CommandPayloads['approveRequest']
      const req = mockRequests.find((r) => r.id === p.requestId)
      if (req) {
        req.status = 'Approved'
        req.reviewedAt = new Date().toISOString()
      }
      return (req || mockRequests[0]) as CommandReturns[A]
    }
    case 'rejectRequest': {
      const p = payload as CommandPayloads['rejectRequest']
      const req = mockRequests.find((r) => r.id === p.requestId)
      if (req) {
        req.status = 'Rejected'
        req.reviewedAt = new Date().toISOString()
      }
      return (req || mockRequests[0]) as CommandReturns[A]
    }

    // Group 6: Roots & Announcements
    case 'setLessonsRoot': {
      const p = payload as CommandPayloads['setLessonsRoot']
      const old = mockConfig.lessonsRootPath
      mockConfig.lessonsRootPath = p.newPath
      return {
        success: true,
        previousRoot: old,
        newRoot: p.newPath,
        passwordsPreserved: 0,
        passwordsRemapped: 0,
        passwordsRemoved: 0,
      } as CommandReturns[A]
    }
    case 'pickFolder':
      return { selectedPath: 'C:\\Lessons' } as CommandReturns[A]
    case 'pickAnnouncementFile':
      return {
        success: true,
        content: 'הודעת מערכת לדוגמה',
        fileType: 'text',
        isHtml: false,
      } as CommandReturns[A]

    // Group 7: Admin & System
    case 'loginAdmin': {
      const p = payload as CommandPayloads['loginAdmin']
      const isFullAdmin = p?.password === '1234'
      const isPriEtzChaim = p?.password === '5678'
      const role = isFullAdmin ? 'admin' : isPriEtzChaim ? 'priEtzChaim' : 'none'
      const ok = role !== 'none'
      if (ok) {
        dispatchMockEvent('adminAccessGranted', null)
      } else {
        dispatchMockEvent('adminAccessDenied', { reason: 'סיסמה שגויה' })
      }
      return { success: ok, role } as CommandReturns[A]
    }
    case 'logoutAdmin': {
      dispatchMockEvent('returnedToKiosk', null)
      return { success: true } as CommandReturns[A]
    }
    case 'getConfig':
      return mockConfig as CommandReturns[A]
    case 'updateConfig': {
      const p = payload as CommandPayloads['updateConfig']
      mockConfig = { ...mockConfig, ...p }
      return { success: true } as CommandReturns[A]
    }
    case 'getLogs':
      return mockLogs as CommandReturns[A]
    case 'requestMaintenanceExit':
      return { success: true, exiting: true } as CommandReturns[A]
    case 'openEmergencyExit':
      return { success: true } as CommandReturns[A]
    case 'getSystemInfo':
      return {
        machineName: 'SHMAATA-DEV-01',
        osVersion: 'Windows 11 Pro (Mock)',
        appVersion: '1.2.0',
        isDevMode: true,
        adminRole: 'admin',
        hasPriEtzChaimPassword: false,
      } as CommandReturns[A]

    // Group 8: Pri Etz Chaim
    case 'priEtzChaimGetStatus':
      return {
        hasData: true,
        lastUpdatedUtc: new Date().toISOString(),
        studentCount: 2,
      } as CommandReturns[A]
    case 'priEtzChaimLookupById': {
      const p = payload as CommandPayloads['priEtzChaimLookupById']
      const norm = (p?.id || '').replace(/[\s\-]/g, '').toUpperCase()
      const found = norm === '12345678' || norm === '012345678' || norm === 'A1234567'
      return {
        found,
        normalizedId: norm,
        displayName: found ? 'יעקב לוי' : null,
        lastUpdatedUtc: new Date().toISOString(),
        error: found ? null : 'לא נמצאה תיקייה למספר זה.',
      } as CommandReturns[A]
    }
    case 'priEtzChaimBrowse':
      return {
        currentPath: (payload as CommandPayloads['priEtzChaimBrowse'])?.path || '',
        folders: [{ name: 'פרק א', path: 'פרק א', isProtected: false, subFolderCount: 0 }],
        files: [
          {
            fileName: 'הגהה_דף_ב.docx',
            relativePath: 'הגהה_דף_ב.docx',
            fullPath: 'C:\\Mock\\pri-etz-chaim\\012345678\\הגהה_דף_ב.docx',
            sizeBytes: 48_000,
            fileExtension: '.docx',
            lastModified: new Date().toISOString(),
            duration: '',
          },
          {
            fileName: 'סיכום_כללי.pdf',
            relativePath: 'סיכום_כללי.pdf',
            fullPath: 'C:\\Mock\\pri-etz-chaim\\012345678\\סיכום_כללי.pdf',
            sizeBytes: 420_000,
            fileExtension: '.pdf',
            lastModified: new Date().toISOString(),
            duration: '',
          },
        ],
      } as CommandReturns[A]
    case 'priEtzChaimGetFolderFiles':
      return [] as CommandReturns[A]
    case 'priEtzChaimStartCopy':
    case 'priEtzChaimAppendCopy':
      return {
        jobId: `pec_job_${Date.now()}`,
        status: 'Running',
        totalFiles: 1,
        totalBytes: 48_000,
        addedCount: action === 'priEtzChaimAppendCopy' ? 1 : undefined,
      } as CommandReturns[A]
    case 'priEtzChaimBrowseUsb':
      return {
        currentPath: (payload as CommandPayloads['priEtzChaimBrowseUsb'])?.path || 'E:\\',
        folders: [{ name: 'פרי עץ חיים', path: 'E:\\פרי עץ חיים' }],
      } as CommandReturns[A]
    case 'priEtzChaimPreviewImport':
      return {
        validStudentCount: 12,
        totalFileCount: 38,
        totalBytes: 14_500_000,
        missingIdFolders: ['כללי'],
        duplicateIdGroups: [],
        emptyFolders: ['משה כהן 33333333'],
      } as CommandReturns[A]
    case 'priEtzChaimImportFolder':
      return {
        success: true,
        validStudentCount: 12,
        totalFileCount: 38,
        totalBytes: 14_500_000,
        lastUpdatedUtc: new Date().toISOString(),
      } as CommandReturns[A]

    default: {
      const _exhaustiveCheck: never = action
      throw new BridgeError(`Command not supported in mock: ${_exhaustiveCheck}`, 'CommandNotFound')
    }
  }
}
