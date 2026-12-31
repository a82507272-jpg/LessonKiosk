import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { MainView } from '../MainView'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'

describe('MainView Component', () => {
  beforeEach(() => {
    useKioskStore.setState({
      connectedDrives: [
        {
          driveLetter: 'E:',
          volumeLabel: 'USB',
          totalSizeBytes: 16_000_000_000,
          totalFreeSpaceBytes: 8_000_000_000,
          availableFreeSpaceBytes: 8_000_000_000,
          driveFormat: 'FAT32',
          isReady: true,
          displayName: 'USB (E:)',
          formattedAvailableSpace: '7.5 GB',
          formattedTotalSize: '14.9 GB',
        },
      ],
      selectedDrive: {
        driveLetter: 'E:',
        volumeLabel: 'USB',
        totalSizeBytes: 16_000_000_000,
        totalFreeSpaceBytes: 8_000_000_000,
        availableFreeSpaceBytes: 8_000_000_000,
        driveFormat: 'FAT32',
        isReady: true,
        displayName: 'USB (E:)',
        formattedAvailableSpace: '7.5 GB',
        formattedTotalSize: '14.9 GB',
      },
      currentView: 'main',
    })
  })

  it('renders primary action cards and USB info', () => {
    render(<MainView />)

    expect(screen.getByText('בחירת שיעורים והעתקה ל-USB')).toBeInTheDocument()
    expect(screen.getByText('הגשת שיעור חדש מעמדתך')).toBeInTheDocument()
    expect(screen.getByText(/7.5 ג"ב/)).toBeInTheDocument()
  })

  it('requires at least 4 characters for search and shows warning', async () => {
    render(<MainView />)

    const input = screen.getByPlaceholderText(/חפש שיעור/)
    const searchBtn = screen.getByRole('button', { name: 'חיפוש' })

    fireEvent.change(input, { target: { value: 'קיד' } }) // 3 chars
    fireEvent.click(searchBtn)

    expect(
      screen.getByText('יש להזין לפחות 4 אותיות לחיפוש שיעורים'),
    ).toBeInTheDocument()
  })

  it('performs search and displays results when input is 4 or more chars', async () => {
    vi.spyOn(bridge, 'send').mockResolvedValueOnce({
      folders: [
        {
          name: 'קידושין',
          relativePath: 'קידושין',
          fullPath: 'C:\\lessons\\קידושין',
          fileCount: 12,
        },
      ],
      files: [
        {
          fileName: 'קידושין_דף_ב.mp3',
          relativePath: 'קידושין/קידושין_דף_ב.mp3',
          fullPath: 'C:\\lessons\\קידושין\\קידושין_דף_ב.mp3',
          sizeBytes: 15_000_000,
          fileExtension: '.mp3',
          lastModified: '2026-10-01',
          formattedDuration: '45:00',
          formattedSize: '14.3 MB',
        },
      ],
    })

    render(<MainView />)

    const input = screen.getByPlaceholderText(/חפש שיעור/)
    const searchBtn = screen.getByRole('button', { name: 'חיפוש' })

    fireEvent.change(input, { target: { value: 'קידושין' } })
    fireEvent.click(searchBtn)

    await waitFor(() => {
      expect(screen.getByText('קידושין_דף_ב.mp3')).toBeInTheDocument()
      expect(screen.getByText('פתח תיקייה')).toBeInTheDocument()
    })
  })

  it('navigates to copy view when clicking copy card', () => {
    render(<MainView />)

    const copyCard = screen.getByText('בחירת שיעורים והעתקה ל-USB').closest('.cursor-pointer')!
    fireEvent.click(copyCard)

    expect(useKioskStore.getState().currentView).toBe('copy')
  })

  it('calls onRequestTrigger when clicking request card', () => {
    const handleRequestTrigger = vi.fn()
    render(<MainView onRequestTrigger={handleRequestTrigger} />)

    const reqCard = screen.getByText('הגשת שיעור חדש מעמדתך').closest('.cursor-pointer')!
    fireEvent.click(reqCard)

    expect(handleRequestTrigger).toHaveBeenCalledTimes(1)
  })
})
