import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { describe, it, expect, vi, beforeEach } from 'vitest'
import { PriEtzChaimImportPane } from '../PriEtzChaimImportPane'
import { useAdminStore } from '@/admin/store/useAdminStore'
import { bridge } from '@/bridge/WebBridgeClient'

vi.mock('@/bridge/WebBridgeClient', () => ({
  bridge: {
    send: vi.fn(),
    on: vi.fn(),
    off: vi.fn(),
  },
}))

describe('PriEtzChaimImportPane Component', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    useAdminStore.setState({
      drives: [
        {
          driveLetter: 'E:\\',
          volumeLabel: 'USB',
          totalSizeBytes: 1000,
          totalFreeSpaceBytes: 1000,
          availableFreeSpaceBytes: 1000,
          driveFormat: 'FAT32',
          isReady: true,
          displayName: 'USB (E:\\)',
          formattedAvailableSpace: '1 GB',
          formattedTotalSize: '1 GB',
        },
      ],
      isImporting: false,
    })

    vi.mocked(bridge.send).mockImplementation(async (action: string) => {
      if (action === 'priEtzChaimGetStatus') {
        return { hasData: true, lastUpdatedUtc: new Date().toISOString(), studentCount: 4 }
      }
      if (action === 'priEtzChaimBrowseUsb') {
        return { currentPath: 'E:\\פרי עץ חיים', folders: [] }
      }
      if (action === 'priEtzChaimPreviewImport') {
        return {
          validStudentCount: 0,
          totalFileCount: 0,
          totalBytes: 0,
          missingIdFolders: ['תיקייה בלי מזהה'],
          duplicateIdGroups: [],
          emptyFolders: [],
        }
      }
      return {}
    })
  })

  it('shows concentrated alerts and blocks import when 0 valid student folders exist', async () => {
    render(<PriEtzChaimImportPane />)

    await waitFor(() => {
      expect(bridge.send).toHaveBeenCalledWith('priEtzChaimBrowseUsb', { path: 'E:\\' })
    })

    fireEvent.click(screen.getByRole('button', { name: 'סקור תיקייה לפני החלפה' }))

    await waitFor(() => {
      expect(screen.getByText('תיקייה בלי מזהה')).toBeInTheDocument()
    })

    expect(screen.getByRole('button', { name: 'בצע החלפה מלאה של המאגר' })).toBeDisabled()
  })
})
