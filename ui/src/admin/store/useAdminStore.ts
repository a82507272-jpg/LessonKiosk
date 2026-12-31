import { create } from 'zustand'
import { bridge } from '@/bridge/WebBridgeClient'
import type {
  AdminRole,
  UsbDriveInfo,
  PendingRequest,
  FolderNode,
  AppDesignConfig,
  SystemInfo,
  LogEntry,
  LogCategory,
} from '@/bridge/bridgeTypes'

export type AdminPane = 'dashboard' | 'folders' | 'requests' | 'priEtzChaim' | 'settings' | 'logs'

export interface AdminState {
  // Navigation
  activePane: AdminPane
  adminRole: AdminRole
  isLoading: boolean
  isImporting: boolean

  // Data
  drives: UsbDriveInfo[]
  pendingRequests: PendingRequest[]
  folderTree: FolderNode | null
  appConfig: AppDesignConfig | null
  systemInfo: SystemInfo | null
  logs: LogEntry[]
  logFilterCategory: LogCategory | 'all'
  totalLessonsCount: number

  // Audio Player
  activeAudioRequest: PendingRequest | null

  // Actions
  init: () => () => void
  setActivePane: (pane: AdminPane) => void
  setIsImporting: (isImporting: boolean) => void
  playAudio: (req: PendingRequest) => void
  closeAudio: () => void

  // Data Refreshers
  refreshDashboard: () => Promise<void>
  refreshRequests: () => Promise<void>
  refreshLogs: (category?: LogCategory | 'all') => Promise<void>
  refreshFolderTree: () => Promise<void>
  refreshConfig: () => Promise<void>

  // Requests
  approveRequest: (requestId: string, overrideTargetFolderPath?: string) => Promise<boolean>
  rejectRequest: (requestId: string) => Promise<boolean>

  // Folders & Management
  createFolder: (parentPath: string, folderName: string) => Promise<boolean>
  renameEntry: (targetPath: string, newName: string) => Promise<boolean>
  deleteEntry: (targetPath: string) => Promise<boolean>
  setFolderPassword: (folderPath: string) => Promise<boolean>
  removeFolderPassword: (folderPath: string) => Promise<boolean>

  // Settings
  setLessonsRoot: (newPath: string) => Promise<{ success: boolean; newRoot?: string; message?: string }>
  pickFolder: (initialPath?: string) => Promise<string | null>
  pickAnnouncementFile: () => Promise<{ success: boolean; content?: string; fileType?: string; fileName?: string; error?: string }>
  changeAdminPassword: (newPassword: string) => Promise<boolean>
  changePriEtzChaimPassword: (newPassword: string | null) => Promise<boolean>
  changeContentPassword: (newPassword: string) => Promise<boolean>
  updateConfig: (partial: Partial<AppDesignConfig>) => Promise<boolean>

  // System
  logoutAdmin: () => Promise<void>
  requestMaintenanceExit: () => Promise<void>
}

export function countTreeFiles(node: FolderNode | null): number {
  if (!node) return 0
  let count = node.files && node.files.length > 0 ? node.files.length : node.fileCount || 0
  if (node.subFolders && node.subFolders.length > 0) {
    for (const sub of node.subFolders) {
      count += countTreeFiles(sub)
    }
  }
  return count
}

export const useAdminStore = create<AdminState>((set, get) => ({
  activePane: 'dashboard',
  adminRole: 'admin',
  isLoading: false,
  isImporting: false,

  drives: [],
  pendingRequests: [],
  folderTree: null,
  appConfig: null,
  systemInfo: null,
  logs: [],
  logFilterCategory: 'all',
  totalLessonsCount: 0,

  activeAudioRequest: null,

  init: () => {
    // Initial fetch of core admin data (role-aware so PriEtzChaim does not trigger FullAdmin-only commands)
    const refreshAll = async () => {
      set({ isLoading: true })
      try {
        const [drives, config, sysInfo] = await Promise.all([
          bridge.send('getConnectedDrives').catch(() => []),
          bridge.send('getConfig').catch(() => null),
          bridge.send('getSystemInfo').catch(() => null),
        ])

        const role: AdminRole = sysInfo?.adminRole || 'admin'

        if (role === 'priEtzChaim') {
          set({
            adminRole: role,
            drives: drives || [],
            appConfig: config,
            systemInfo: sysInfo,
            isLoading: false,
          })
          return
        }

        const [tree, requests] = await Promise.all([
          bridge.send('getFolderTree', { includeFiles: false }).catch(() => null),
          bridge.send('getPendingRequests').catch(() => []),
        ])

        const totalCount = countTreeFiles(tree)

        set({
          adminRole: role,
          drives: drives || [],
          folderTree: tree,
          pendingRequests: requests || [],
          appConfig: config,
          systemInfo: sysInfo,
          totalLessonsCount: totalCount,
          isLoading: false,
        })
      } catch (e) {
        console.error('Error during admin init:', e)
        set({ isLoading: false })
      }
    }

    refreshAll()

    // Push event handlers
    const onDrivesChanged = (drives: UsbDriveInfo[]) => {
      set({ drives: Array.isArray(drives) ? drives : [] })
    }

    const onFolderTreeChanged = () => {
      if (get().adminRole !== 'priEtzChaim') {
        get().refreshFolderTree()
      }
    }

    bridge.on('drivesChanged', onDrivesChanged)
    bridge.on('folderTreeChanged', onFolderTreeChanged)

    return () => {
      bridge.off('drivesChanged', onDrivesChanged)
      bridge.off('folderTreeChanged', onFolderTreeChanged)
    }
  },

  setIsImporting: (isImporting) => set({ isImporting }),

  setActivePane: (pane) => {
    set({ activePane: pane })
    // Refresh relevant pane data on entry
    if (pane === 'dashboard') {
      get().refreshDashboard()
    } else if (pane === 'requests') {
      get().refreshRequests()
    } else if (pane === 'logs') {
      get().refreshLogs()
    } else if (pane === 'folders') {
      get().refreshFolderTree()
    } else if (pane === 'settings') {
      get().refreshConfig()
    }
  },

  playAudio: (req) => {
    set({ activeAudioRequest: req })
  },

  closeAudio: () => {
    set({ activeAudioRequest: null })
  },

  refreshDashboard: async () => {
    try {
      const [drives, tree, requests, config] = await Promise.all([
        bridge.send('getConnectedDrives').catch(() => []),
        bridge.send('getFolderTree', { includeFiles: false }).catch(() => null),
        bridge.send('getPendingRequests').catch(() => []),
        bridge.send('getConfig').catch(() => null),
      ])

      const totalCount = countTreeFiles(tree)
      set({
        drives: drives || [],
        folderTree: tree,
        pendingRequests: requests || [],
        appConfig: config,
        totalLessonsCount: totalCount,
      })
    } catch (e) {
      console.error('refreshDashboard failed:', e)
    }
  },

  refreshRequests: async () => {
    try {
      const requests = await bridge.send('getPendingRequests')
      set({ pendingRequests: requests || [] })
    } catch (e) {
      console.error('refreshRequests failed:', e)
    }
  },

  refreshLogs: async (category) => {
    const cat = category ?? get().logFilterCategory
    set({ logFilterCategory: cat })
    try {
      const logs = await bridge.send('getLogs', {
        category: cat === 'all' ? undefined : cat,
        limit: 100,
      })
      set({ logs: logs || [] })
    } catch (e) {
      console.error('refreshLogs failed:', e)
    }
  },

  refreshFolderTree: async () => {
    try {
      const tree = await bridge.send('getFolderTree', { includeFiles: false })
      const totalCount = countTreeFiles(tree)
      set({ folderTree: tree, totalLessonsCount: totalCount })
    } catch (e) {
      console.error('refreshFolderTree failed:', e)
    }
  },

  refreshConfig: async () => {
    try {
      const cfg = await bridge.send('getConfig')
      set({ appConfig: cfg })
    } catch (e) {
      console.error('refreshConfig failed:', e)
    }
  },

  approveRequest: async (requestId, overrideTargetFolderPath) => {
    try {
      await bridge.send('approveRequest', {
        requestId,
        overrideTargetFolderPath: overrideTargetFolderPath || undefined,
      })
      if (get().activeAudioRequest?.id === requestId) {
        set({ activeAudioRequest: null })
      }
      await get().refreshRequests()
      return true
    } catch (e) {
      console.error('approveRequest failed:', e)
      throw e
    }
  },

  rejectRequest: async (requestId) => {
    try {
      await bridge.send('rejectRequest', { requestId })
      if (get().activeAudioRequest?.id === requestId) {
        set({ activeAudioRequest: null })
      }
      await get().refreshRequests()
      return true
    } catch (e) {
      console.error('rejectRequest failed:', e)
      throw e
    }
  },

  createFolder: async (parentPath, folderName) => {
    try {
      await bridge.send('createFolder', { parentPath, folderName })
      await get().refreshFolderTree()
      return true
    } catch (e) {
      console.error('createFolder failed:', e)
      throw e
    }
  },

  renameEntry: async (targetPath, newName) => {
    try {
      await bridge.send('renameEntry', { targetPath, newName })
      await get().refreshFolderTree()
      return true
    } catch (e) {
      console.error('renameEntry failed:', e)
      throw e
    }
  },

  deleteEntry: async (targetPath) => {
    try {
      await bridge.send('deleteEntry', { targetPath })
      await get().refreshFolderTree()
      return true
    } catch (e) {
      console.error('deleteEntry failed:', e)
      throw e
    }
  },

  setFolderPassword: async (folderPath) => {
    try {
      // General Unified Content PIN protection
      await bridge.send('setFolderPassword', { folderPath })
      await get().refreshFolderTree()
      return true
    } catch (e) {
      console.error('setFolderPassword failed:', e)
      throw e
    }
  },

  removeFolderPassword: async (folderPath) => {
    try {
      await bridge.send('removeFolderPassword', { folderPath })
      await get().refreshFolderTree()
      return true
    } catch (e) {
      console.error('removeFolderPassword failed:', e)
      throw e
    }
  },

  setLessonsRoot: async (newPath) => {
    try {
      const res = await bridge.send('setLessonsRoot', { newPath })
      if (res && res.success) {
        const currentCfg = get().appConfig
        if (currentCfg) {
          set({ appConfig: { ...currentCfg, lessonsRootPath: res.newRoot || newPath } })
        }
        await get().refreshFolderTree()
        return { success: true, newRoot: res.newRoot }
      }
      return { success: false, message: 'הפעולה נכשלה' }
    } catch (e: any) {
      console.error('setLessonsRoot failed:', e)
      return { success: false, message: e.message || 'שגיאה בעדכון ספריית שורש' }
    }
  },

  pickFolder: async (initialPath) => {
    try {
      const res = await bridge.send('pickFolder', { initialPath })
      return res?.selectedPath || null
    } catch (e) {
      console.error('pickFolder failed:', e)
      return null
    }
  },

  pickAnnouncementFile: async () => {
    try {
      const res = await bridge.send('pickAnnouncementFile')
      return res
    } catch (e: any) {
      console.error('pickAnnouncementFile failed:', e)
      return { success: false, error: e.message }
    }
  },

  changeAdminPassword: async (newPassword) => {
    try {
      await bridge.send('changeAdminPassword', { newPassword })
      return true
    } catch (e) {
      console.error('changeAdminPassword failed:', e)
      throw e
    }
  },

  changePriEtzChaimPassword: async (newPassword) => {
    try {
      const res = await bridge.send('changePriEtzChaimPassword', { newPassword })
      const currentSysInfo = get().systemInfo
      if (currentSysInfo) {
        set({
          systemInfo: {
            ...currentSysInfo,
            hasPriEtzChaimPassword: Boolean(res?.hasPassword),
          },
        })
      }
      return true
    } catch (e) {
      console.error('changePriEtzChaimPassword failed:', e)
      throw e
    }
  },

  changeContentPassword: async (newPassword) => {
    try {
      await bridge.send('changeContentPassword', { newPassword })
      return true
    } catch (e) {
      console.error('changeContentPassword failed:', e)
      throw e
    }
  },

  updateConfig: async (partial) => {
    try {
      const current = get().appConfig || {}
      const updated = { ...current, ...partial }
      await bridge.send('updateConfig', updated)
      set({ appConfig: updated as AppDesignConfig })
      return true
    } catch (e) {
      console.error('updateConfig failed:', e)
      throw e
    }
  },

  logoutAdmin: async () => {
    set({ activeAudioRequest: null })
    try {
      await bridge.send('logoutAdmin')
    } catch (e) {
      console.error('logoutAdmin failed:', e)
    }
  },

  requestMaintenanceExit: async () => {
    set({ activeAudioRequest: null })
    try {
      await bridge.send('requestMaintenanceExit', { reason: 'AdminRequested' })
    } catch (e) {
      console.error('requestMaintenanceExit failed:', e)
    }
  },
}))
