import { render, screen, act, waitFor } from '@testing-library/react'
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { PriEtzChaimView } from '../PriEtzChaimView'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'

vi.mock('@/bridge/WebBridgeClient', () => ({
  bridge: {
    send: vi.fn(),
    on: vi.fn(),
    off: vi.fn(),
  },
}))

describe('PriEtzChaimView Component', () => {
  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.setSystemTime(new Date('2026-12-31T01:30:10.000Z'))

    useKioskStore.setState({
      priEtzChaimStudent: {
        id: '012345678',
        displayName: 'יעקב לוי',
        lastUpdatedUtc: '2026-12-31T01:30:00.000Z',
      },
      connectedDrives: [],
      selectedDrive: null,
      selectedPaths: new Set(),
      selectedFiles: new Map(),
      selectedFolders: new Map(),
      totalSelectedBytes: 0,
      selectedFilesCount: 0,
      selectedFoldersCount: 0,
    })

    vi.mocked(bridge.send).mockResolvedValue({
      currentPath: '',
      folders: [],
      files: [],
    } as any)
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.clearAllMocks()
  })

  it('renders student greeting, ticks last-updated seconds live, and omits copy-all button', async () => {
    render(<PriEtzChaimView />)

    await waitFor(() => {
      expect(bridge.send).toHaveBeenCalledWith('priEtzChaimBrowse', {
        studentId: '012345678',
        path: '',
      })
    })

    expect(screen.getByText('שלום יעקב לוי')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'העתק הכל' })).not.toBeInTheDocument()

    const badge = screen.getByTestId('pec-last-updated')
    expect(badge).toHaveTextContent('לפני 10 שניות')

    await act(async () => {
      vi.advanceTimersByTime(3000)
    })

    expect(badge).toHaveTextContent('לפני 13 שניות')
  })
})
