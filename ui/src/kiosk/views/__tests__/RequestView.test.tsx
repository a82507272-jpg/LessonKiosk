import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { RequestView } from '../RequestView'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'

describe('RequestView Component', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    useKioskStore.setState({
      selectedDrive: {
        driveLetter: 'E:\\',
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
      currentView: 'request',
    })
  })

  it('renders form inputs correctly', () => {
    render(<RequestView />)

    expect(screen.getByText('טופס בקשת הוספת שיעור')).toBeInTheDocument()
    expect(screen.getByLabelText(/קובץ שמע מה-USB/)).toBeInTheDocument()
    expect(screen.getByLabelText(/שם השיעור/)).toBeInTheDocument()
    expect(screen.getByLabelText(/שם התלמיד/)).toBeInTheDocument()
    expect(screen.getByLabelText(/תיקיית יעד מבוקשת במאגר/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /עיון ב-USB/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /בחירה מהעץ/ })).toBeInTheDocument()
  })

  it('opens USB picker and allows navigating into a folder, selecting a file and going back', async () => {
    // 1st call for E:\, 2nd call for subfolder E:\Music, 3rd call going back up to E:\
    const browseMock = vi.spyOn(bridge, 'send').mockImplementation(async (action, payload) => {
      if (action === 'browseFolder') {
        const p = (payload as { path?: string })?.path || ''
        if (p.includes('Music')) {
          return {
            currentPath: 'E:\\Music',
            folders: [],
            files: [
              {
                fileName: 'shiur1.mp3',
                fullPath: 'E:\\Music\\shiur1.mp3',
                relativePath: 'Music\\shiur1.mp3',
                sizeBytes: 1000,
                fileExtension: '.mp3',
                lastModified: '2026-01-01',
              },
            ],
          }
        }
        return {
          currentPath: 'E:\\',
          folders: [{ name: 'Music', path: 'E:\\Music', relativePath: 'Music' }],
          files: [],
        }
      }
      return null
    })

    render(<RequestView />)

    // Open USB file picker
    fireEvent.click(screen.getByRole('button', { name: /עיון ב-USB/ }))

    await waitFor(() => {
      expect(screen.getByText('Music')).toBeInTheDocument()
    })

    // Click into 'Music' folder
    fireEvent.click(screen.getByText('Music'))

    await waitFor(() => {
      expect(screen.getByText('shiur1.mp3')).toBeInTheDocument()
      // Verify back button "אחורה" is visible in FileExplorer
      expect(screen.getByRole('button', { name: /אחורה/ })).toBeInTheDocument()
    })

    // Click on file shiur1.mp3 to select it directly
    fireEvent.click(screen.getByTestId('file-row-shiur1.mp3'))

    // The modal should close and form inputs should be populated
    await waitFor(() => {
      const sourceInput = screen.getByLabelText(/קובץ שמע מה-USB/) as HTMLInputElement
      expect(sourceInput.value).toBe('E:\\Music\\shiur1.mp3')
      const lessonInput = screen.getByLabelText(/שם השיעור/) as HTMLInputElement
      expect(lessonInput.value).toBe('shiur1')
    })
  })

  it('renders drive selector when multiple USB drives are connected and switches drive', async () => {
    const browseMock = vi.spyOn(bridge, 'send').mockImplementation(async (action) => {
      if (action === 'browseFolder') {
        return {
          currentPath: '',
          folders: [],
          files: [],
        }
      }
      return null
    })

    useKioskStore.setState({
      connectedDrives: [
        {
          driveLetter: 'E:\\',
          volumeLabel: 'USB1',
          totalSizeBytes: 16_000_000_000,
          totalFreeSpaceBytes: 8_000_000_000,
          availableFreeSpaceBytes: 8_000_000_000,
          driveFormat: 'FAT32',
          isReady: true,
          displayName: 'USB1 (E:)',
        },
        {
          driveLetter: 'F:\\',
          volumeLabel: 'USB2',
          totalSizeBytes: 32_000_000_000,
          totalFreeSpaceBytes: 16_000_000_000,
          availableFreeSpaceBytes: 16_000_000_000,
          driveFormat: 'FAT32',
          isReady: true,
          displayName: 'USB2 (F:)',
        },
      ],
      selectedDrive: {
        driveLetter: 'E:\\',
        volumeLabel: 'USB1',
        totalSizeBytes: 16_000_000_000,
        totalFreeSpaceBytes: 8_000_000_000,
        availableFreeSpaceBytes: 8_000_000_000,
        driveFormat: 'FAT32',
        isReady: true,
        displayName: 'USB1 (E:)',
      },
    })

    render(<RequestView />)

    // Open USB file picker
    fireEvent.click(screen.getByRole('button', { name: /עיון ב-USB/ }))

    await waitFor(() => {
      const driveSelect = screen.getByRole('combobox', { name: /בחר כונן מקור/ })
      expect(driveSelect).toBeInTheDocument()
      fireEvent.change(driveSelect, { target: { value: 'F:\\' } })
    })

    await waitFor(() => {
      expect(browseMock).toHaveBeenCalledWith('browseFolder', expect.objectContaining({ path: 'F:\\' }))
    })
  })

  it('opens Target Folder tree picker, allows navigating and selecting existing folder', async () => {
    vi.spyOn(bridge, 'send').mockImplementation(async (action, payload) => {
      if (action === 'browseFolder') {
        const p = (payload as { path?: string })?.path || ''
        if (p === 'הלכה') {
          return {
            currentPath: 'הלכה',
            folders: [{ name: 'שבת', path: 'הלכה/שבת' }],
            files: [],
          }
        }
        return {
          currentPath: '',
          folders: [{ name: 'הלכה', path: 'הלכה' }],
          files: [],
        }
      }
      return null
    })

    render(<RequestView />)

    // Open Target Folder Picker
    fireEvent.click(screen.getByRole('button', { name: /בחירה מהעץ/ }))

    await waitFor(() => {
      expect(screen.getByText('בחירת תיקיית יעד במאגר השיעורים')).toBeInTheDocument()
      expect(screen.getByText('הלכה')).toBeInTheDocument()
    })

    // Navigate into 'הלכה'
    fireEvent.click(screen.getByText('הלכה'))

    await waitFor(() => {
      expect(screen.getByText('שבת')).toBeInTheDocument()
    })

    // Select this location
    fireEvent.click(screen.getByRole('button', { name: /בחר תיקייה נוכחית זו/ }))

    // Target folder input should now contain 'הלכה'
    const targetInput = screen.getByLabelText(/תיקיית יעד מבוקשת במאגר/) as HTMLInputElement
    expect(targetInput.value).toBe('הלכה')
  })

  it('allows specifying a new folder in target tree that will be created upon admin approval', async () => {
    vi.spyOn(bridge, 'send').mockImplementation(async (action) => {
      if (action === 'browseFolder') {
        return {
          currentPath: 'הלכה',
          folders: [],
          files: [],
        }
      }
      return null
    })

    render(<RequestView />)

    fireEvent.click(screen.getByRole('button', { name: /בחירה מהעץ/ }))

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /צור תיקייה חדשה במיקום זה/ })).toBeInTheDocument()
    })

    // Open new folder creation panel
    fireEvent.click(screen.getByRole('button', { name: /צור תיקייה חדשה במיקום זה/ }))

    const newFolderInput = screen.getByPlaceholderText(/סדר מועד \/ פרק ראשון/)
    fireEvent.change(newFolderInput, { target: { value: 'עירובין' } })

    // Click confirm with new folder
    fireEvent.click(screen.getByRole('button', { name: /בחר עם תיקייה זו/ }))

    const targetInput = screen.getByLabelText(/תיקיית יעד מבוקשת במאגר/) as HTMLInputElement
    expect(targetInput.value).toBe('הלכה/עירובין')
  })

  it('disables autocomplete on studentName and form to protect privacy', () => {
    render(<RequestView />)

    const studentInput = screen.getByLabelText(/שם התלמיד/)
    expect(studentInput).toHaveAttribute('autocomplete', 'off')
    expect(studentInput).toHaveAttribute('name', 'student_name_no_history')
  })

  it('redirects to main view after successful submission', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const switchViewSpy = vi.fn()
    useKioskStore.setState({ switchView: switchViewSpy })

    vi.spyOn(bridge, 'send').mockImplementation(async (action) => {
      if (action === 'submitRequest') {
        return { success: true }
      }
      return null
    })

    render(<RequestView />)

    // Fill required inputs
    const fileInput = screen.getByLabelText(/קובץ שמע מה-USB/)
    const studentInput = screen.getByLabelText(/שם התלמיד/)
    const submitBtn = screen.getByRole('button', { name: /שלח שיעור לאישור/ })

    fireEvent.change(fileInput, { target: { value: 'E:\\shiur.mp3' } })
    fireEvent.change(studentInput, { target: { value: 'תלמיד אנונימי' } })

    const form = submitBtn.closest('form')!
    fireEvent.submit(form)

    await waitFor(() => {
      expect(screen.getByText(/בקשתך הוגשה בהצלחה/)).toBeInTheDocument()
    })

    // Advance timer past redirect delay (1500ms)
    vi.advanceTimersByTime(1600)

    expect(switchViewSpy).toHaveBeenCalledWith('main')
    vi.useRealTimers()
  })

  it('does not submit form when Enter is pressed in an input field', async () => {
    const submitSpy = vi.fn()
    useKioskStore.setState({ submitRequestWithProgress: submitSpy })

    render(<RequestView />)

    const studentInput = screen.getByLabelText(/שם התלמיד/)
    fireEvent.change(studentInput, { target: { value: 'יוסי' } })
    fireEvent.keyDown(studentInput, { key: 'Enter', code: 'Enter' })

    expect(submitSpy).not.toHaveBeenCalled()
  })
})
