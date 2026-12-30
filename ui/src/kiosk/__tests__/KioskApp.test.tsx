import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen, fireEvent, act } from '@testing-library/react'
import * as React from 'react'
import { KioskApp } from '../KioskApp'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'

// Mock bridge
vi.mock('@/bridge/WebBridgeClient', () => ({
  bridge: {
    send: vi.fn().mockImplementation((action: string) => {
      switch (action) {
        case 'getConnectedDrives':
          return Promise.resolve([])
        case 'getConfig':
          return Promise.resolve({
            studioName: 'שמעתא - מאגר השיעורים',
            copyButtonText: 'בחירת שיעורים והעתקה ל-USB',
            requestButtonText: 'הגשת שיעור חדש מעמדתך',
          })
        case 'getSystemInfo':
          return Promise.resolve({ isDevMode: false, appVersion: '1.2.0' })
        default:
          return Promise.resolve({})
      }
    }),
    on: vi.fn(),
    off: vi.fn(),
  },
}))

describe('KioskApp Component', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    useKioskStore.setState({
      currentView: 'idle',
      connectedDrives: [],
      selectedDrive: null,
      isCopying: false,
      copyProgress: null,
      isCopyModalOpen: false,
      isCopyMinimized: false,
      lastCompletedJobSummary: null,
    })
  })

  it('renders idle view by default when currentView is idle', () => {
    render(<KioskApp />)
    expect(screen.getByAltText('שמעתא - מערכת שיעורי תורה')).toBeDefined()
  })

  it('renders main view when currentView is main and connectedDrives exist', () => {
    useKioskStore.setState({
      currentView: 'main',
      connectedDrives: [
        {
          driveLetter: 'E:\\',
          volumeLabel: 'MY_USB',
          totalSizeBytes: 32000000000,
          totalFreeSpaceBytes: 16000000000,
          availableFreeSpaceBytes: 16000000000,
          driveFormat: 'FAT32',
          isReady: true,
          displayName: 'MY_USB (E:)',
          formattedAvailableSpace: '15 GB',
          formattedTotalSize: '30 GB',
        },
      ],
      selectedDrive: {
        driveLetter: 'E:\\',
        volumeLabel: 'MY_USB',
        totalSizeBytes: 32000000000,
        totalFreeSpaceBytes: 16000000000,
        availableFreeSpaceBytes: 16000000000,
        driveFormat: 'FAT32',
        isReady: true,
        displayName: 'MY_USB (E:)',
        formattedAvailableSpace: '15 GB',
        formattedTotalSize: '30 GB',
      },
    })

    render(<KioskApp />)
    expect(screen.getByText('בחירת שיעורים והעתקה ל-USB')).toBeDefined()
  })

  it('triggers emergency exit on Ctrl + Alt + Shift + F12', () => {
    render(<KioskApp />)
    fireEvent.keyDown(window, {
      key: 'F12',
      code: 'F12',
      ctrlKey: true,
      altKey: true,
      shiftKey: true,
    })

    expect(bridge.send).toHaveBeenCalledWith('openEmergencyExit')
  })

  it('opens admin PIN pad on Ctrl + Shift + A', () => {
    render(<KioskApp />)
    fireEvent.keyDown(window, {
      key: 'a',
      code: 'KeyA',
      ctrlKey: true,
      altKey: false,
      shiftKey: true,
    })

    expect(screen.getByText('🔒 כניסת מנהל מערכת')).toBeDefined()
  })
})
