import { describe, expect, it, vi } from 'vitest'
import type { ActionName } from '../bridgeTypes'
import { handleMockCommand } from '../browserMock'

const ALL_37_COMMANDS: ActionName[] = [
  'getConnectedDrives',
  'devToggleInternalDrives',
  'getFolderTree',
  'getFolderFiles',
  'browseFolder',
  'searchFolderTree',
  'createFolder',
  'renameEntry',
  'deleteEntry',
  'resolveUsbDestination',
  'verifyFolderPassword',
  'verifyContentPassword',
  'changeContentPassword',
  'setFolderPassword',
  'removeFolderPassword',
  'startCopy',
  'appendCopy',
  'startCopyFolder',
  'cancelCopy',
  'getActiveJobs',
  'submitRequest',
  'getPendingRequests',
  'getAllRequests',
  'approveRequest',
  'rejectRequest',
  'setLessonsRoot',
  'pickFolder',
  'pickAnnouncementFile',
  'loginAdmin',
  'logoutAdmin',
  'verifyAdminPassword',
  'changeAdminPassword',
  'getConfig',
  'updateConfig',
  'getLogs',
  'requestMaintenanceExit',
  'getSystemInfo',
]

describe('browserMock - Complete 37 Commands Coverage', () => {
  it('covers exactly 37 commands', () => {
    expect(ALL_37_COMMANDS.length).toBe(37)
    const unique = new Set(ALL_37_COMMANDS)
    expect(unique.size).toBe(37)
  })

  it('handles every command without unhandled exceptions', async () => {
    const dispatchMockEvent = vi.fn()

    const payloads: Partial<Record<ActionName, any>> = {
      getFolderFiles: { folderPath: 'עיון/בבא קמא' },
      browseFolder: { path: 'עיון' },
      searchFolderTree: { query: 'פתיחה' },
      createFolder: { parentPath: 'עיון', folderName: 'חדש' },
      renameEntry: { targetPath: 'עיון/ישן', newName: 'חדש' },
      deleteEntry: { targetPath: 'עיון/למחיקה' },
      resolveUsbDestination: { driveLetter: 'E:\\' },
      verifyFolderPassword: { folderPath: 'מוגן', password: '1234' },
      verifyContentPassword: { password: '1234' },
      changeContentPassword: { newPassword: '4321' },
      setFolderPassword: { folderPath: 'עיון', password: '1234' },
      removeFolderPassword: { folderPath: 'עיון' },
      startCopy: { targetDrive: 'E:\\', files: [{ sourcePath: 'C:\\a.mp3' }] },
      appendCopy: { targetDrive: 'E:\\', files: [{ sourcePath: 'C:\\b.mp3' }] },
      startCopyFolder: { sourceFolderPath: 'עיון', targetDrive: 'E:\\' },
      cancelCopy: { jobId: 'job_test' },
      submitRequest: { sourceFilePath: 'E:\\a.mp3', studentName: 'משה' },
      approveRequest: { requestId: 'req_demo_1' },
      rejectRequest: { requestId: 'req_demo_1' },
      setLessonsRoot: { newPath: 'D:\\Lessons' },
      pickFolder: { initialPath: 'C:\\' },
      loginAdmin: { password: '1234' },
      verifyAdminPassword: { password: '1234' },
      changeAdminPassword: { newPassword: '4321' },
      updateConfig: { studioName: 'ישיבה חדשה' },
      getLogs: { limit: 10 },
      requestMaintenanceExit: { reason: 'AdminRequested' },
    }

    for (const cmd of ALL_37_COMMANDS) {
      const res = await handleMockCommand(cmd, payloads[cmd], dispatchMockEvent)
      expect(res).toBeDefined()
    }
  })

  it('correctly reports invalid folder password with UnauthorizedFolderAccess', async () => {
    const dispatchMockEvent = vi.fn()
    await expect(
      handleMockCommand(
        'getFolderFiles',
        { folderPath: 'מוגן', password: 'wrong' },
        dispatchMockEvent,
      ),
    ).rejects.toThrow('סיסמת תיקייה שגויה או חסרה')
  })
})
