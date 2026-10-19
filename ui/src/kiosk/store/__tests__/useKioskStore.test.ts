import { describe, it, expect, beforeEach, vi } from 'vitest'
import { useKioskStore, getRelativeDestinationForFile } from '../useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'
import type { UsbDriveInfo, LessonFile, FolderNode } from '@/bridge/bridgeTypes'

describe('useKioskStore', () => {
  beforeEach(() => {
    // Reset state before each test
    useKioskStore.setState({
      connectedDrives: [],
      selectedDrive: null,
      currentView: 'idle',
      selectedPaths: new Set(),
      selectedFiles: new Map(),
      selectedFolders: new Map(),
      totalSelectedBytes: 0,
      selectedFilesCount: 0,
      selectedFoldersCount: 0,
      unlockedFolders: new Set(),
      folderPasswords: new Map(),
      isCopying: false,
      activeJobId: null,
      activeCopyFilePaths: new Set(),
      copyProgress: null,
      isCopyModalOpen: false,
      isCopyMinimized: false,
      currentCopyDestFolder: null,
      currentCopyDestLabel: null,
      lastCompletedJobSummary: null,
    })
  })

  it('manages USB drives and updates selectedDrive', () => {
    const mockDrive: UsbDriveInfo = {
      driveLetter: 'E:',
      volumeLabel: 'DISKONKEY',
      totalSizeBytes: 32_000_000_000,
      totalFreeSpaceBytes: 16_000_000_000,
      availableFreeSpaceBytes: 16_000_000_000,
      driveFormat: 'FAT32',
      isReady: true,
      displayName: 'DISKONKEY (E:)',
      formattedAvailableSpace: '14.9 GB',
      formattedTotalSize: '29.8 GB',
    }

    useKioskStore.getState().setDrives([mockDrive])
    expect(useKioskStore.getState().connectedDrives).toHaveLength(1)
    expect(useKioskStore.getState().selectedDrive?.driveLetter).toBe('E:')
  })

  it('correctly tracks selected items and computes total bytes', () => {
    const file1: LessonFile = {
      fileName: 'lesson1.mp3',
      relativePath: 'gemara/lesson1.mp3',
      fullPath: 'C:\\lessons\\gemara\\lesson1.mp3',
      sizeBytes: 10_000_000,
      fileExtension: '.mp3',
      lastModified: '2026-10-01',
      formattedDuration: '45:00',
      formattedSize: '9.5 MB',
    }

    const file2: LessonFile = {
      fileName: 'lesson2.mp3',
      relativePath: 'gemara/lesson2.mp3',
      fullPath: 'C:\\lessons\\gemara\\lesson2.mp3',
      sizeBytes: 15_000_000,
      fileExtension: '.mp3',
      lastModified: '2026-10-02',
      formattedDuration: '60:00',
      formattedSize: '14.3 MB',
    }

    const paths = new Set([file1.fullPath, file2.fullPath])
    const filesMap = new Map([
      [file1.fullPath, file1],
      [file2.fullPath, file2],
    ])

    useKioskStore.getState().setSelectedItems(paths, filesMap)

    expect(useKioskStore.getState().selectedFilesCount).toBe(2)
    expect(useKioskStore.getState().totalSelectedBytes).toBe(25_000_000)

    useKioskStore.getState().clearSelection()
    expect(useKioskStore.getState().selectedFilesCount).toBe(0)
    expect(useKioskStore.getState().totalSelectedBytes).toBe(0)
  })

  it('handles startCopy and updates copy state', async () => {
    const mockDrive: UsbDriveInfo = {
      driveLetter: 'E:',
      volumeLabel: 'USB',
      totalSizeBytes: 32_000_000_000,
      totalFreeSpaceBytes: 16_000_000_000,
      availableFreeSpaceBytes: 16_000_000_000,
      driveFormat: 'FAT32',
      isReady: true,
      displayName: 'USB (E:)',
      formattedAvailableSpace: '14.9 GB',
      formattedTotalSize: '29.8 GB',
    }
    useKioskStore.getState().setDrives([mockDrive])

    const file: LessonFile = {
      fileName: 'shmaata1.mp3',
      relativePath: 'shmaata1.mp3',
      fullPath: 'C:\\lessons\\shmaata1.mp3',
      sizeBytes: 5_000_000,
      fileExtension: '.mp3',
      lastModified: '2026-10-01',
      formattedDuration: '30:00',
      formattedSize: '4.8 MB',
    }

    useKioskStore.getState().setSelectedItems(
      new Set([file.fullPath]),
      new Map([[file.fullPath, file]]),
    )

    const sendSpy = vi.spyOn(bridge, 'send').mockResolvedValueOnce({
      jobId: 'job-123',
      status: 'Queued',
      totalFiles: 1,
      totalBytes: 5_000_000,
    })

    const started = await useKioskStore.getState().startCopy('שיעורים שהועתקו')
    expect(started).toBe(true)
    expect(sendSpy).toHaveBeenCalledWith('startCopy', expect.objectContaining({
      targetDrive: 'E:',
      destinationFolder: 'שיעורים שהועתקו',
    }))

    expect(useKioskStore.getState().isCopying).toBe(true)
    expect(useKioskStore.getState().activeJobId).toBe('job-123')
    expect(useKioskStore.getState().isCopyModalOpen).toBe(true)
  })

  it('resets session correctly', () => {
    useKioskStore.setState({
      selectedPaths: new Set(['file-a']),
      totalSelectedBytes: 1000,
      unlockedFolders: new Set(['folder-1']),
      isCopyModalOpen: true,
    })

    useKioskStore.getState().resetSession()

    expect(useKioskStore.getState().selectedPaths.size).toBe(0)
    expect(useKioskStore.getState().totalSelectedBytes).toBe(0)
    expect(useKioskStore.getState().unlockedFolders.size).toBe(0)
    expect(useKioskStore.getState().isCopyModalOpen).toBe(false)
  })

  it('handles submitRequestWithProgress and updates copyMode to upload', async () => {
    const sendSpy = vi.spyOn(bridge, 'send').mockResolvedValueOnce({
      id: 'req_123',
      studentName: 'שמעון',
      lessonName: 'שיעור בעיון',
      originalFileName: 'lesson.mp3',
      pendingFilePath: 'C:\\pending\\lesson.mp3',
      fileSizeBytes: 15_000_000,
      submittedAt: new Date().toISOString(),
      status: 'Pending',
    })

    const promise = useKioskStore.getState().submitRequestWithProgress({
      sourceFilePath: 'E:\\lesson.mp3',
      lessonName: 'שיעור בעיון',
      studentName: 'שמעון',
      requestedTargetFolderPath: 'הלכה',
    })

    // Assert immediate state while uploading
    expect(useKioskStore.getState().isCopying).toBe(true)
    expect(useKioskStore.getState().copyMode).toBe('upload')
    expect(useKioskStore.getState().isCopyModalOpen).toBe(true)
    expect(useKioskStore.getState().copyProgress?.copyMode).toBe('upload')
    expect(useKioskStore.getState().copyProgress?.currentFileName).toBe('שיעור בעיון')

    const result = await promise
    expect(result).toBe(true)
    expect(sendSpy).toHaveBeenCalledWith('submitRequest', expect.objectContaining({
      sourceFilePath: 'E:\\lesson.mp3',
      lessonName: 'שיעור בעיון',
      studentName: 'שמעון',
      requestedTargetFolderPath: 'הלכה',
    }))

    // Completed summary
    expect(useKioskStore.getState().isCopying).toBe(false)
    expect(useKioskStore.getState().lastCompletedJobSummary?.status).toBe('Completed')
    expect(useKioskStore.getState().lastCompletedJobSummary?.copyMode).toBe('upload')
  })

  it('correctly resolves relative destination path preserving direct parent folder', () => {
    // 1. Direct subfolder
    const file1: LessonFile = {
      fileName: 'lesson1.mp3',
      relativePath: 'bava_kama/lesson1.mp3',
      fullPath: 'C:\\lessons\\bava_kama\\lesson1.mp3',
      sizeBytes: 1000,
      fileExtension: '.mp3',
      lastModified: '2026-10-01',
      formattedDuration: '10:00',
      formattedSize: '1 MB',
    }
    expect(getRelativeDestinationForFile(file1)).toBe('bava_kama/lesson1.mp3')

    // 2. Nested deep subfolder - extracts direct parent
    const file2: LessonFile = {
      fileName: 'lesson2.mp3',
      relativePath: 'shas/berachot/perek1/lesson2.mp3',
      fullPath: 'C:\\lessons\\shas\\berachot\\perek1\\lesson2.mp3',
      sizeBytes: 2000,
      fileExtension: '.mp3',
      lastModified: '2026-10-01',
      formattedDuration: '20:00',
      formattedSize: '2 MB',
    }
    expect(getRelativeDestinationForFile(file2)).toBe('perek1/lesson2.mp3')

    // 3. Root file (no subfolder)
    const file3: LessonFile = {
      fileName: 'intro.mp3',
      relativePath: 'intro.mp3',
      fullPath: 'C:\\lessons\\intro.mp3',
      sizeBytes: 3000,
      fileExtension: '.mp3',
      lastModified: '2026-10-01',
      formattedDuration: '05:00',
      formattedSize: '3 MB',
    }
    expect(getRelativeDestinationForFile(file3)).toBe('intro.mp3')
  })

  it('startCopy preserves direct parent folder when copying single files', async () => {
    const mockDrive: UsbDriveInfo = {
      driveLetter: 'F:',
      volumeLabel: 'USB_DISK',
      totalSizeBytes: 32_000_000_000,
      totalFreeSpaceBytes: 16_000_000_000,
      availableFreeSpaceBytes: 16_000_000_000,
      driveFormat: 'FAT32',
      isReady: true,
      displayName: 'USB_DISK (F:)',
      formattedAvailableSpace: '14.9 GB',
      formattedTotalSize: '29.8 GB',
    }
    useKioskStore.getState().setDrives([mockDrive])

    const nestedFile: LessonFile = {
      fileName: 'halacha1.mp3',
      relativePath: 'halacha/shabbat/halacha1.mp3',
      fullPath: 'C:\\lessons\\halacha\\shabbat\\halacha1.mp3',
      sizeBytes: 4_000_000,
      fileExtension: '.mp3',
      lastModified: '2026-10-01',
      formattedDuration: '25:00',
      formattedSize: '3.8 MB',
    }

    useKioskStore.getState().setSelectedItems(
      new Set([nestedFile.fullPath]),
      new Map([[nestedFile.fullPath, nestedFile]]),
    )

    const sendSpy = vi.spyOn(bridge, 'send').mockResolvedValueOnce({
      jobId: 'job-parent-preserve',
      status: 'Queued',
      totalFiles: 1,
      totalBytes: 4_000_000,
    })

    const started = await useKioskStore.getState().startCopy('שיעורים שהועתקו')
    expect(started).toBe(true)
    expect(sendSpy).toHaveBeenCalledWith('startCopy', expect.objectContaining({
      targetDrive: 'F:',
      destinationFolder: 'שיעורים שהועתקו',
      files: [
        expect.objectContaining({
          sourcePath: 'C:\\lessons\\halacha\\shabbat\\halacha1.mp3',
          relativeDestinationPath: 'shabbat/halacha1.mp3',
        }),
      ],
    }))
  })

  it('refreshDrives automatically transitions from idle to main when drives are connected', async () => {
    useKioskStore.setState({ currentView: 'idle', connectedDrives: [], selectedDrive: null })

    const mockDrive: UsbDriveInfo = {
      driveLetter: 'G:',
      volumeLabel: 'SAN_DISK',
      totalSizeBytes: 16_000_000_000,
      totalFreeSpaceBytes: 8_000_000_000,
      availableFreeSpaceBytes: 8_000_000_000,
      driveFormat: 'FAT32',
      isReady: true,
      displayName: 'SAN_DISK (G:)',
      formattedAvailableSpace: '7.4 GB',
      formattedTotalSize: '14.9 GB',
    }

    vi.spyOn(bridge, 'send').mockResolvedValueOnce([mockDrive])

    const drives = await useKioskStore.getState().refreshDrives()
    expect(drives).toHaveLength(1)
    expect(useKioskStore.getState().currentView).toBe('main')
    expect(useKioskStore.getState().selectedDrive?.driveLetter).toBe('G:')
  })

  it('refreshDrives remains on idle when no drives are connected', async () => {
    useKioskStore.setState({ currentView: 'idle', connectedDrives: [], selectedDrive: null })

    vi.spyOn(bridge, 'send').mockResolvedValueOnce([])

    const drives = await useKioskStore.getState().refreshDrives()
    expect(drives).toHaveLength(0)
    expect(useKioskStore.getState().currentView).toBe('idle')
    expect(useKioskStore.getState().selectedDrive).toBeNull()
  })
})
