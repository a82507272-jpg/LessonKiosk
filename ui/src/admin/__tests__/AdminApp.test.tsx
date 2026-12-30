import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen, fireEvent } from '@testing-library/react'
import * as React from 'react'
import { AdminApp } from '../AdminApp'
import { useAdminStore } from '@/admin/store/useAdminStore'
import { bridge } from '@/bridge/WebBridgeClient'

// Mock bridge with proper return types for all admin calls
vi.mock('@/bridge/WebBridgeClient', () => ({
  bridge: {
    send: vi.fn().mockImplementation((action: string) => {
      switch (action) {
        case 'getConnectedDrives':
          return Promise.resolve([])
        case 'getPendingRequests':
          return Promise.resolve([])
        case 'getLogs':
          return Promise.resolve([])
        case 'getFolderTree':
          return Promise.resolve(null)
        case 'getConfig':
          return Promise.resolve({
            studioName: 'עמדת ניהול שמעתא',
            lessonsRootPath: 'C:\\Lessons',
          })
        case 'getSystemInfo':
          return Promise.resolve({
            machineName: 'KIOSK-MAIN',
            osVersion: 'Windows 10',
            appVersion: '1.2.0',
            isDevMode: false,
          })
        default:
          return Promise.resolve({})
      }
    }),
    on: vi.fn(),
    off: vi.fn(),
  },
}))

describe('AdminApp Component', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    useAdminStore.setState({
      activePane: 'dashboard',
      isLoading: false,
      drives: [],
      pendingRequests: [],
      folderTree: null,
      appConfig: {
        studioName: 'עמדת ניהול שמעתא',
        idlePromptText: '',
        copyButtonText: '',
        requestButtonText: '',
        primaryColor: '#2563EB',
        backgroundColor: '#F8FAFC',
        textColor: '#0F172A',
        logoPath: '',
        backgroundImagePath: '',
        enableAnimations: true,
        noiseReductionFolders: [],
        destinationFolderName: 'שיעורים שהועתקו',
        lessonsRootPath: 'C:\\Lessons',
        customTexts: {},
        blockProtectedFoldersAccess: false,
        protectedFoldersBlockedMessage: '',
        idleAnnouncementEnabled: false,
        idleAnnouncementTitle: '',
        idleAnnouncementType: 'none',
        idleAnnouncementContent: '',
        idleAnnouncementFileName: '',
        idleAnnouncementAutoScroll: false,
        idleAnnouncementScrollSpeed: 25,
      },
      systemInfo: {
        machineName: 'KIOSK-MAIN',
        osVersion: 'Windows 10',
        appVersion: '1.2.0',
        isDevMode: false,
      },
      logs: [],
      totalLessonsCount: 15,
      activeAudioRequest: null,
    })
  })

  it('renders sidebar navigation items and active dashboard pane', () => {
    render(<AdminApp />)

    expect(screen.getByTitle('לוח בקרה')).toBeDefined()
    expect(screen.getByTitle('ניהול תיקיות')).toBeDefined()
    expect(screen.getByTitle('בקשות שיעורים')).toBeDefined()
    expect(screen.getByTitle('הגדרות מערכת')).toBeDefined()
    expect(screen.getByTitle('יומן פעילות')).toBeDefined()
    expect(screen.getByText('שלום למנהל המערכת 👋')).toBeDefined()
  })

  it('switches panes when clicking navigation buttons', () => {
    render(<AdminApp />)

    const logsBtn = screen.getByTitle('יומן פעילות')
    fireEvent.click(logsBtn)

    expect(useAdminStore.getState().activePane).toBe('logs')
  })

  it('opens maintenance exit confirmation dialog on button click', () => {
    render(<AdminApp />)

    const maintBtn = screen.getByTitle('יציאה לתחזוקת Windows')
    fireEvent.click(maintBtn)

    expect(screen.getByText('יציאה למצב תחזוקה של Windows')).toBeDefined()
    expect(screen.getByText('צא לתחזוקה')).toBeDefined()
  })

  it('triggers emergency exit on Ctrl + Alt + Shift + F12', () => {
    render(<AdminApp />)
    fireEvent.keyDown(window, {
      key: 'F12',
      code: 'F12',
      ctrlKey: true,
      altKey: true,
      shiftKey: true,
    })

    expect(bridge.send).toHaveBeenCalledWith('openEmergencyExit')
  })
})
