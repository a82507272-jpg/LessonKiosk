import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { DestChoiceModal } from '../DestChoiceModal'
import { bridge } from '@/bridge/WebBridgeClient'

describe('DestChoiceModal Component', () => {
  const onChooseDefault = vi.fn()
  const onChooseCustom = vi.fn()
  const onCancel = vi.fn()

  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('renders default destination and custom choice option', () => {
    render(
      <DestChoiceModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onChooseDefault={onChooseDefault}
        onChooseCustom={onChooseCustom}
        onCancel={onCancel}
      />
    )

    expect(screen.getByText(/תיקיית ברירת מחדל: 'שיעורים שהועתקו'/)).toBeInTheDocument()
    expect(screen.getByText('בחר או צור תיקייה ב-USB')).toBeInTheDocument()
  })

  it('calls onChooseDefault when default folder option is clicked', () => {
    render(
      <DestChoiceModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onChooseDefault={onChooseDefault}
        onChooseCustom={onChooseCustom}
        onCancel={onCancel}
      />
    )

    const defaultBtn = screen.getByText(/תיקיית ברירת מחדל/).closest('button')
    expect(defaultBtn).toBeInTheDocument()
    fireEvent.click(defaultBtn!)

    expect(onChooseDefault).toHaveBeenCalled()
  })

  it('switches to custom USB folder browser and allows selecting a subfolder', async () => {
    render(
      <DestChoiceModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onChooseDefault={onChooseDefault}
        onChooseCustom={onChooseCustom}
        onCancel={onCancel}
      />
    )

    const customBtn = screen.getByText('בחר או צור תיקייה ב-USB').closest('button')
    fireEvent.click(customBtn!)

    // Subfolders from browserMock should be loaded
    await waitFor(() => {
      expect(screen.getByText('הרב יוסף')).toBeInTheDocument()
    }, { timeout: 3000 })

    const checkbox = screen.getAllByRole('checkbox')[1]
    fireEvent.click(checkbox)

    const confirmBtn = screen.getByRole('button', { name: /העתק לתיקייה המסומנת/ })
    fireEvent.click(confirmBtn)

    expect(onChooseCustom).toHaveBeenCalled()
  })

  it('allows creating a new folder and shows inline form', async () => {
    const sendSpy = vi.spyOn(bridge, 'send')

    render(
      <DestChoiceModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onChooseDefault={onChooseDefault}
        onChooseCustom={onChooseCustom}
        onCancel={onCancel}
      />
    )

    const customBtn = screen.getByText('בחר או צור תיקייה ב-USB').closest('button')
    fireEvent.click(customBtn!)

    await waitFor(() => {
      expect(screen.getByText('+ צור תיקייה חדשה במיקום זה')).toBeInTheDocument()
    })

    fireEvent.click(screen.getByText('+ צור תיקייה חדשה במיקום זה'))

    const input = screen.getByPlaceholderText('שם התיקייה החדשה...')
    expect(input).toBeInTheDocument()

    fireEvent.change(input, { target: { value: 'שיעורי שבת' } })
    const createBtn = screen.getByRole('button', { name: 'צור' })
    fireEvent.click(createBtn)

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('createFolder', expect.objectContaining({
        folderName: 'שיעורי שבת',
      }))
    })
  })

  it('renders drive selector with total size and volume name without free space text', () => {
    const onSelectDrive = vi.fn()
    const mockDrives = [
      {
        driveLetter: 'E:',
        volumeLabel: 'SanDisk',
        displayName: 'SanDisk (E:) - 8.0 GB פנוי מתוך 16 GB',
        formattedTotalSize: '16 GB',
        formattedAvailableSpace: '8.0 GB',
        totalSizeBytes: 17179869184,
        totalFreeSpaceBytes: 8589934592,
        availableFreeSpaceBytes: 8589934592,
        driveFormat: 'FAT32',
        isReady: true,
      },
      {
        driveLetter: 'F:',
        volumeLabel: 'Kingston',
        displayName: 'Kingston (F:) - 12.0 GB פנוי מתוך 32 GB',
        formattedTotalSize: '32 GB',
        formattedAvailableSpace: '12.0 GB',
        totalSizeBytes: 34359738368,
        totalFreeSpaceBytes: 12884901888,
        availableFreeSpaceBytes: 12884901888,
        driveFormat: 'NTFS',
        isReady: true,
      },
    ]

    render(
      <DestChoiceModal
        open={true}
        driveLetter="E:"
        connectedDrives={mockDrives}
        onSelectDrive={onSelectDrive}
        defaultFolderName="שיעורים שהועתקו"
        onChooseDefault={onChooseDefault}
        onChooseCustom={onChooseCustom}
        onCancel={onCancel}
      />
    )

    const select = screen.getByRole('combobox', { name: 'בחר כונן יעד' })
    expect(select).toBeInTheDocument()

    // Expect formatted total size and label, and NOT "פנוי"
    expect(screen.getByText('SanDisk (E:) - 16 ג"ב')).toBeInTheDocument()
    expect(screen.getByText('Kingston (F:) - 32 ג"ב')).toBeInTheDocument()
    expect(select).not.toHaveTextContent('פנוי')

    fireEvent.change(select, { target: { value: 'F:' } })
    expect(onSelectDrive).toHaveBeenCalledWith(mockDrives[1])
  })
})

