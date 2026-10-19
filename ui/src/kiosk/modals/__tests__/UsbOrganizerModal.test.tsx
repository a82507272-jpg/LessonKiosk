import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { UsbOrganizerModal } from '../UsbOrganizerModal'
import { bridge } from '@/bridge/WebBridgeClient'

describe('UsbOrganizerModal Component', () => {
  const onClose = vi.fn()

  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('renders modal header, action buttons and loads items', async () => {
    render(
      <UsbOrganizerModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onClose={onClose}
      />
    )

    expect(screen.getByText('ארגון קבצים ב-USB')).toBeInTheDocument()
    expect(screen.getByText('תיקייה חדשה')).toBeInTheDocument()
    expect(screen.getByText(/שינוי שם/)).toBeInTheDocument()
    expect(screen.getByText(/מחק/)).toBeInTheDocument()

    // Wait for items from browserMock
    await waitFor(() => {
      expect(screen.getByText('הרב יוסף')).toBeInTheDocument()
    }, { timeout: 3000 })
  })

  it('opens create folder dialog and sends createFolder command', async () => {
    const sendSpy = vi.spyOn(bridge, 'send')

    render(
      <UsbOrganizerModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onClose={onClose}
      />
    )

    const createBtn = screen.getByRole('button', { name: /תיקייה חדשה/ })
    fireEvent.click(createBtn)

    expect(screen.getByText('יצירת תיקייה חדשה ב-USB')).toBeInTheDocument()
    const input = screen.getByPlaceholderText(/שיעורי הלכה/)
    fireEvent.change(input, { target: { value: 'סדר זרעים' } })

    const submitBtn = screen.getByRole('button', { name: 'צור תיקייה' })
    fireEvent.click(submitBtn)

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('createFolder', expect.objectContaining({
        folderName: 'סדר זרעים',
      }))
    })
  })

  it('enables rename button only when exactly one item is selected', async () => {
    render(
      <UsbOrganizerModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onClose={onClose}
      />
    )

    const renameBtn = screen.getByRole('button', { name: /שינוי שם/ })
    expect(renameBtn).toBeDisabled()

    await waitFor(() => {
      expect(screen.getByText('הרב יוסף')).toBeInTheDocument()
    }, { timeout: 4000 })

    // Select an item
    const checkbox = screen.getAllByRole('checkbox')[1] // item checkbox
    fireEvent.click(checkbox)

    expect(renameBtn).not.toBeDisabled()
  })

  it('opens delete confirmation and executes deleteEntry on confirm', async () => {
    const sendSpy = vi.spyOn(bridge, 'send')

    render(
      <UsbOrganizerModal
        open={true}
        driveLetter="E:"
        defaultFolderName="שיעורים שהועתקו"
        onClose={onClose}
      />
    )

    await waitFor(() => {
      expect(screen.getByText('הרב יוסף')).toBeInTheDocument()
    }, { timeout: 4000 })

    // Select first item
    const checkbox = screen.getAllByRole('checkbox')[1]
    fireEvent.click(checkbox)

    const deleteBtn = screen.getByRole('button', { name: /מחק/ })
    expect(deleteBtn).not.toBeDisabled()
    fireEvent.click(deleteBtn)

    // Confirm dialog appears
    expect(screen.getByText('אישור מחיקה לצמיתות')).toBeInTheDocument()
    const confirmBtn = screen.getByRole('button', { name: 'מחק לצמיתות' })
    fireEvent.click(confirmBtn)

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('deleteEntry', expect.objectContaining({
        targetPath: expect.any(String),
      }))
    })
  })
})
