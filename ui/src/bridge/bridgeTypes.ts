/**
 * WebBridge Types - Single source of truth aligned with C# Backend
 * Aligned with docs/specs/מפרט_מלא_WebBridge_Csharp.md
 */

// --- Base Envelopes ---
export interface WebBridgeRequest<T = any> {
  id: string
  action: string
  payload?: T
}

export interface WebBridgeResponse<T = any> {
  id: string
  action: string
  success: boolean
  data: T | null
  error: string | null
  errorType: string | null
}

export interface WebBridgeEvent<T = any> {
  event: string
  data: T
}

// --- Data Models ---
export interface UsbDriveInfo {
  driveLetter: string
  volumeLabel: string
  totalSizeBytes: number
  totalFreeSpaceBytes: number
  availableFreeSpaceBytes: number
  driveFormat: string
  isReady: boolean
  displayName: string
  formattedAvailableSpace: string
  formattedTotalSize: string
}

export interface LessonFile {
  fileName: string
  relativePath: string
  fullPath: string
  sizeBytes: number
  fileExtension: string
  lastModified: string
  duration?: string
  formattedDuration: string
  formattedSize: string
}

export interface FolderNode {
  name: string
  relativePath: string
  fullPath: string
  isPasswordProtected: boolean
  subFolders: FolderNode[]
  files: LessonFile[]
  fileCount: number
  indexedSizeBytes?: number | null
  indexedFileCount?: number | null
}

export interface FolderSearchResult {
  name: string
  relativePath: string
  fullPath: string
  fileCount: number
}

export interface SearchTreeResult {
  files: LessonFile[]
  folders: FolderSearchResult[]
}

export type CopyJobStatus =
  | 'Queued'
  | 'Running'
  | 'Completed'
  | 'CompletedWithErrors'
  | 'Cancelled'
  | 'Faulted'

export type CopyFileStatus =
  | 'Pending'
  | 'Copying'
  | 'Completed'
  | 'Skipped'
  | 'Failed'

export interface CopyProgress {
  jobId: string
  status: CopyJobStatus
  copyMode?: 'download' | 'upload'
  currentFileName: string
  currentFileIndex: number
  totalFiles: number
  currentFileBytesTransferred: number
  currentFileTotalBytes: number
  totalBytesTransferred: number
  totalBytes: number
  percentOverall: number
  percentCurrentFile: number
  bytesPerSecond: number
  estimatedSecondsRemaining?: number | null
  message?: string | null
}

export interface CopyFileItem {
  sourcePath: string
  relativeDestinationPath: string
  destinationPath: string
  sizeBytes: number
  bytesTransferred: number
  status: CopyFileStatus
  errorMessage?: string | null
}

export interface CopyJob {
  id: string
  targetDrive: string
  destinationFolder?: string | null
  items: CopyFileItem[]
  status: CopyJobStatus
  totalBytes: number
  bytesTransferred: number
  totalFiles: number
  filesCompleted: number
  filesFailed?: number
  filesSkipped?: number
}

export type RequestStatus = 'Pending' | 'Approved' | 'Rejected'

export interface PendingRequest {
  id: string
  studentName: string
  lessonName: string
  note?: string | null
  requestedTargetFolderPath?: string | null
  originalFileName: string
  pendingFilePath: string
  fileSizeBytes: number
  submittedAt: string
  status: RequestStatus
  reviewedAt?: string | null
  finalTargetPath?: string | null
  audioUrl: string
}

export interface AppDesignConfig {
  studioName: string
  idlePromptText: string
  copyButtonText: string
  requestButtonText: string
  primaryColor: string
  backgroundColor: string
  textColor: string
  logoPath: string
  backgroundImagePath: string
  enableAnimations: boolean
  noiseReductionFolders: string[]
  destinationFolderName: string
  lessonsRootPath: string
  customTexts: Record<string, string>
  blockProtectedFoldersAccess: boolean
  protectedFoldersBlockedMessage: string
  idleAnnouncementEnabled: boolean
  idleAnnouncementTitle: string
  idleAnnouncementType: 'none' | 'text' | 'markdown' | 'image' | 'docx' | 'html'
  idleAnnouncementContent: string
  idleAnnouncementFileName: string
  idleAnnouncementAutoScroll: boolean
  idleAnnouncementScrollSpeed: number
  priEtzChaimDestinationFolderName?: string
}

export type AdminRole = 'none' | 'admin' | 'priEtzChaim'
export type UsbDestinationScope = 'lessons' | 'priEtzChaim'

export type LogCategory = 'Copy' | 'Request' | 'Admin' | 'Security' | 'System'
export type LogSeverity = 'Info' | 'Warning' | 'Error'

export interface LogEntry {
  id: string
  timestamp: string
  category: LogCategory
  severity: LogSeverity
  action: string
  message: string
  details: Record<string, string>
}

export interface SystemInfo {
  machineName: string
  osVersion: string
  appVersion: string
  isDevMode?: boolean
  adminRole?: AdminRole
  hasPriEtzChaimPassword?: boolean
}

// --- 37 Command Types Map ---
export interface CommandPayloads {
  // Group 1: USB & Dev (2)
  getConnectedDrives: void
  devToggleInternalDrives: void

  // Group 2: File Explorer & Search (8)
  getFolderTree: { includeFiles?: boolean }
  getFolderFiles: { folderPath: string; password?: string; recursive?: boolean }
  browseFolder: {
    path: string
    password?: string
    mode?: 'both' | 'folder' | 'file'
    allowedUsbRoot?: string
    allowedExtensions?: string[]
  }
  getAudioDurations: { paths: string[] }
  searchFolderTree: { query: string }
  createFolder: { parentPath: string; folderName: string; allowedUsbRoot?: string }
  renameEntry: { targetPath: string; newName: string; allowedUsbRoot?: string }
  deleteEntry: { targetPath: string; allowedUsbRoot?: string }
  resolveUsbDestination: { driveLetter: string; scope?: UsbDestinationScope }

  // Group 3: Passwords & Protection (5)
  verifyFolderPassword: { folderPath: string; password?: string }
  verifyContentPassword: { password: string }
  changeContentPassword: { newPassword: string }
  setFolderPassword: { folderPath: string; password?: string }
  removeFolderPassword: { folderPath: string }

  // Group 4: Copy Engine (5)
  startCopy: {
    targetDrive: string
    files: Array<{
      sourcePath: string
      relativeDestinationPath?: string
      folderPassword?: string
    }>
    folderPassword?: string
    folderPasswords?: Record<string, string>
    destinationFolder?: string
    duplicateAction?: 'Overwrite' | 'Skip' | 'Rename'
  }
  appendCopy: {
    jobId?: string
    targetDrive: string
    files: Array<{
      sourcePath: string
      relativeDestinationPath?: string
      folderPassword?: string
    }>
    folderPassword?: string
    folderPasswords?: Record<string, string>
    destinationFolder?: string
    duplicateAction?: 'Overwrite' | 'Skip' | 'Rename'
  }
  startCopyFolder: {
    sourceFolderPath: string
    targetDrive: string
    relativeTargetRoot?: string
    folderPassword?: string
    duplicateAction?: 'Overwrite' | 'Skip' | 'Rename'
  }
  cancelCopy: { jobId: string }
  getActiveJobs: void

  // Group 5: Requests (5)
  submitRequest: {
    sourceFilePath: string
    studentName: string
    lessonName?: string
    note?: string
    requestedTargetFolderPath?: string
  }
  getPendingRequests: void
  getAllRequests: void
  approveRequest: { requestId: string; overrideTargetFolderPath?: string; adminPassword?: string }
  rejectRequest: { requestId: string }

  // Group 6: Roots & Announcements (3)
  setLessonsRoot: { newPath: string }
  pickFolder: { initialPath?: string }
  pickAnnouncementFile: void

  // Group 7: Admin & System (9)
  loginAdmin: { password: string }
  logoutAdmin: void
  verifyAdminPassword: { password: string }
  changeAdminPassword: { newPassword: string }
  changePriEtzChaimPassword: { newPassword: string | null }
  getConfig: void
  updateConfig: Partial<AppDesignConfig>
  getLogs: { category?: LogCategory; limit?: number; skip?: number }
  requestMaintenanceExit: { reason?: 'AdminRequested' | 'Upgrade' | 'Shutdown' }
  getSystemInfo: void
  openEmergencyExit: void

  // Group 8: Pri Etz Chaim (9)
  priEtzChaimGetStatus: void
  priEtzChaimLookupById: { id: string }
  priEtzChaimBrowse: { studentId: string; path?: string }
  priEtzChaimGetFolderFiles: { studentId: string; folderPath?: string }
  priEtzChaimStartCopy: {
    studentId: string
    targetDrive: string
    files: Array<{ sourcePath: string; relativeDestinationPath?: string }>
    destinationFolder?: string
    duplicateAction?: 'Overwrite' | 'Skip' | 'Rename'
  }
  priEtzChaimAppendCopy: {
    studentId: string
    jobId?: string
    targetDrive: string
    files: Array<{ sourcePath: string; relativeDestinationPath?: string }>
    destinationFolder?: string
    duplicateAction?: 'Overwrite' | 'Skip' | 'Rename'
  }
  priEtzChaimBrowseUsb: { path?: string }
  priEtzChaimPreviewImport: { sourceFolderPath: string }
  priEtzChaimImportFolder: { sourceFolderPath: string }
}

export interface CommandReturns {
  // Group 1
  getConnectedDrives: UsbDriveInfo[]
  devToggleInternalDrives: { success: boolean; enabled: boolean; drives: UsbDriveInfo[]; message?: string }

  // Group 2
  getFolderTree: FolderNode
  getFolderFiles: LessonFile[]
  browseFolder: {
    currentPath: string
    isProtected: boolean
    folders: Array<{
      name: string
      path: string
      isProtected: boolean
      subFolderCount: number
      totalSizeBytes?: number | null
      totalFileCount?: number | null
    }>
    files: Array<{
      fileName: string
      relativePath: string
      fullPath: string
      sizeBytes: number
      fileExtension: string
      lastModified: string
      duration: string
    }>
  }
  getAudioDurations: { durations: Record<string, string> }
  searchFolderTree: SearchTreeResult
  createFolder: { success: true }
  renameEntry: { success: true }
  deleteEntry: { success: true }
  resolveUsbDestination: { destinationPath: string }

  // Group 3
  verifyFolderPassword: { isValid: boolean; isBlocked?: boolean }
  verifyContentPassword: { isValid: boolean }
  changeContentPassword: { success: true }
  setFolderPassword: { success: true }
  removeFolderPassword: { success: true }

  // Group 4
  startCopy: { jobId: string; status: string; totalFiles: number; totalBytes: number }
  appendCopy: { jobId: string; status: string; totalFiles: number; totalBytes: number; addedCount: number }
  startCopyFolder: { jobId: string; status: string; totalFiles: number; totalBytes: number }
  cancelCopy: { success: boolean }
  getActiveJobs: CopyJob[]

  // Group 5
  submitRequest: PendingRequest
  getPendingRequests: PendingRequest[]
  getAllRequests: PendingRequest[]
  approveRequest: PendingRequest
  rejectRequest: PendingRequest

  // Group 6
  setLessonsRoot: {
    success: true
    previousRoot: string
    newRoot: string
    passwordsPreserved: number
    passwordsRemapped: number
    passwordsRemoved: number
  }
  pickFolder: { selectedPath: string | null }
  pickAnnouncementFile: {
    success: boolean
    cancelled?: boolean
    filePath?: string
    fileName?: string
    fileType?: 'image' | 'docx' | 'markdown' | 'text'
    content?: string
    isHtml?: boolean
    error?: string
  }

  // Group 7
  loginAdmin: { success: boolean; role?: AdminRole }
  logoutAdmin: { success: true }
  verifyAdminPassword: { isValid: boolean }
  changeAdminPassword: { success: true }
  changePriEtzChaimPassword: { success: true; hasPassword: boolean }
  getConfig: AppDesignConfig
  updateConfig: { success: true }
  getLogs: LogEntry[]
  requestMaintenanceExit: { success: true; exiting: true }
  getSystemInfo: SystemInfo
  openEmergencyExit: { success: boolean }

  // Group 8: Pri Etz Chaim
  priEtzChaimGetStatus: { hasData: boolean; lastUpdatedUtc: string | null; studentCount: number }
  priEtzChaimLookupById: {
    found: boolean
    normalizedId?: string | null
    displayName?: string | null
    lastUpdatedUtc?: string | null
    error?: string | null
  }
  priEtzChaimBrowse: {
    currentPath: string
    folders: Array<{
      name: string
      path: string
      isProtected: boolean
      subFolderCount: number
      totalSizeBytes?: number | null
    }>
    files: Array<{
      fileName: string
      relativePath: string
      fullPath: string
      sizeBytes: number
      fileExtension: string
      lastModified: string
      duration: string
    }>
  }
  priEtzChaimGetFolderFiles: LessonFile[]
  priEtzChaimStartCopy: { jobId: string; status: string; totalFiles: number; totalBytes: number }
  priEtzChaimAppendCopy: { jobId: string; status: string; totalFiles: number; totalBytes: number; addedCount: number }
  priEtzChaimBrowseUsb: { currentPath: string; folders: Array<{ name: string; path: string }> }
  priEtzChaimPreviewImport: {
    validStudentCount: number
    totalFileCount: number
    totalBytes: number
    missingIdFolders: string[]
    duplicateIdGroups: Array<{ id: string; folderNames: string[] }>
    emptyFolders: string[]
  }
  priEtzChaimImportFolder: {
    success: boolean
    validStudentCount: number
    totalFileCount: number
    totalBytes: number
    lastUpdatedUtc: string | null
    error?: string | null
  }
}

export type ActionName = keyof CommandPayloads

export interface PriEtzChaimImportProgress {
  phase: 'copying' | 'swapping' | 'deleting' | 'completed'
  processedFiles: number
  totalFiles: number
  processedBytes: number
  totalBytes: number
  currentItem: string
  percent: number
}

// --- 12 Push Event Types Map ---
export interface EventPayloads {
  usbConnected: UsbDriveInfo
  usbDisconnected: { driveLetter: string }
  drivesChanged: UsbDriveInfo[]
  copyProgress: CopyProgress
  copyJobCompleted: CopyJob
  folderTreeChanged: null
  adminSecretComboTriggered: null
  adminAccessGranted: null
  adminAccessDenied: { reason: string }
  returnedToKiosk: null
  devInternalDrivesToggled: { enabled: boolean }
  priEtzChaimImportProgress: PriEtzChaimImportProgress
}

export type EventName = keyof EventPayloads

declare global {
  interface Window {
    chrome?: {
      webview?: {
        postMessage: (message: any) => void
        addEventListener: (type: 'message', listener: (event: MessageEvent<any>) => void) => void
        removeEventListener: (type: 'message', listener: (event: MessageEvent<any>) => void) => void
      }
    }
  }
}
