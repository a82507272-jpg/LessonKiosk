import { describe, it, expect, beforeEach, vi } from 'vitest'
import { useAdminStore, countTreeFiles } from '../useAdminStore'
import { bridge } from '@/bridge/WebBridgeClient'
import type { FolderNode } from '@/bridge/bridgeTypes'

describe('useAdminStore', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    useAdminStore.setState({
      activePane: 'dashboard',
      isLoading: false,
      drives: [],
      pendingRequests: [],
      folderTree: null,
      appConfig: null,
      systemInfo: null,
      logs: [],
      logFilterCategory: 'all',
      totalLessonsCount: 0,
      activeAudioRequest: null,
    })
  })

  it('initializes and loads drives, requests, tree and config', async () => {
    const cleanup = useAdminStore.getState().init()
    expect(typeof cleanup).toBe('function')

    await useAdminStore.getState().refreshDashboard()

    const state = useAdminStore.getState()
    expect(state.drives.length).toBeGreaterThan(0)
    expect(state.pendingRequests.length).toBeGreaterThan(0)
    expect(state.appConfig).not.toBeNull()
    expect(state.totalLessonsCount).toBeGreaterThan(0)
  })

  it('switches active pane cleanly', () => {
    const { setActivePane } = useAdminStore.getState()
    setActivePane('requests')
    expect(useAdminStore.getState().activePane).toBe('requests')

    setActivePane('settings')
    expect(useAdminStore.getState().activePane).toBe('settings')
  })

  it('plays and closes audio for a pending request', () => {
    const { playAudio, closeAudio } = useAdminStore.getState()
    const mockReq = {
      id: 'req_123',
      studentName: 'משה כהן',
      lessonName: 'בבא מציעא',
      originalFileName: 'bava.mp3',
      pendingFilePath: 'C:\\pending\\bava.mp3',
      fileSizeBytes: 5000000,
      submittedAt: new Date().toISOString(),
      status: 'Pending' as const,
      audioUrl: '',
    }

    playAudio(mockReq)
    expect(useAdminStore.getState().activeAudioRequest?.id).toBe('req_123')

    closeAudio()
    expect(useAdminStore.getState().activeAudioRequest).toBeNull()
  })

  it('approves a request and updates list', async () => {
    useAdminStore.getState().init()
    await new Promise((r) => setTimeout(r, 30))

    const reqs = useAdminStore.getState().pendingRequests
    if (reqs.length > 0) {
      const targetId = reqs[0].id
      const success = await useAdminStore.getState().approveRequest(targetId)
      expect(success).toBe(true)
    }
  })

  it('rejects a request', async () => {
    useAdminStore.getState().init()
    await new Promise((r) => setTimeout(r, 30))

    const reqs = useAdminStore.getState().pendingRequests
    if (reqs.length > 0) {
      const targetId = reqs[0].id
      const success = await useAdminStore.getState().rejectRequest(targetId)
      expect(success).toBe(true)
    }
  })

  it('updates app config', async () => {
    const success = await useAdminStore.getState().updateConfig({
      studioName: 'ישיבת אור ישראל',
    })
    expect(success).toBe(true)
    expect(useAdminStore.getState().appConfig?.studioName).toBe('ישיבת אור ישראל')
  })

  it('countTreeFiles counts fileCount properly when files array is empty', () => {
    const mockTree: FolderNode = {
      name: 'שורש',
      relativePath: '',
      fullPath: 'C:\\lessons',
      isPasswordProtected: false,
      fileCount: 5,
      files: [],
      subFolders: [
        {
          name: 'בבא קמא',
          relativePath: 'bava_kama',
          fullPath: 'C:\\lessons\\bava_kama',
          isPasswordProtected: false,
          fileCount: 12,
          files: [],
          subFolders: [],
        },
      ],
    }

    expect(countTreeFiles(mockTree)).toBe(17)
  })

  it('refreshDashboard calculates totalLessonsCount from folder fileCount when includeFiles is false', async () => {
    const mockTree: FolderNode = {
      name: 'שורש',
      relativePath: '',
      fullPath: 'C:\\lessons',
      isPasswordProtected: false,
      fileCount: 20,
      files: [],
      subFolders: [],
    }

    vi.spyOn(bridge, 'send').mockImplementation(async (command: string) => {
      if (command === 'getFolderTree') return mockTree
      if (command === 'getConnectedDrives') return []
      if (command === 'getPendingRequests') return []
      if (command === 'getConfig') return null
      return null
    })

    await useAdminStore.getState().refreshDashboard()
    expect(useAdminStore.getState().totalLessonsCount).toBe(20)
  })
})
