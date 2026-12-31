import { render, screen, fireEvent, act } from '@testing-library/react'
import { describe, it, expect, vi } from 'vitest'
import { PinPadModal } from '../PinPadModal'

describe('PinPadModal Component', () => {
  it('does not render when open is false', () => {
    render(
      <PinPadModal
        open={false}
        onSubmit={vi.fn()}
        onCancel={vi.fn()}
      />
    )
    expect(screen.queryByTestId('pin-pad-modal')).not.toBeInTheDocument()
  })

  it('renders and allows digit entry, clear and backspace', async () => {
    const handleSubmit = vi.fn()
    const handleCancel = vi.fn()

    render(
      <PinPadModal
        open={true}
        title="הזן קוד אחראי"
        onSubmit={handleSubmit}
        onCancel={handleCancel}
      />
    )

    expect(screen.getByText('הזן קוד אחראי')).toBeInTheDocument()

    // Check LTR direction on numpad grid
    const oneBtn = screen.getByRole('button', { name: '1' })
    expect(oneBtn.closest('[dir="ltr"]')).not.toBeNull()

    // Click digits 1, 2, 3
    await act(async () => {
      fireEvent.click(oneBtn)
      fireEvent.click(screen.getByRole('button', { name: '2' }))
      fireEvent.click(screen.getByRole('button', { name: '3' }))
    })

    // Backspace: deletes 3, leaving 12
    const backspaceBtn = screen.getByLabelText('מחק תו אחרון')
    await act(async () => {
      fireEvent.click(backspaceBtn)
    })

    // Submit
    const submitBtn = screen.getByRole('button', { name: 'אישור' })
    await act(async () => {
      fireEvent.click(submitBtn)
    })

    expect(handleSubmit).toHaveBeenCalledWith('12')
  })

  it('clears all digits when C is clicked', async () => {
    const handleSubmit = vi.fn()
    render(
      <PinPadModal
        open={true}
        onSubmit={handleSubmit}
        onCancel={vi.fn()}
      />
    )

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: '4' }))
      fireEvent.click(screen.getByRole('button', { name: '5' }))
    })

    const clearBtn = screen.getByLabelText('נקה הכל')
    await act(async () => {
      fireEvent.click(clearBtn)
    })

    // When cleared, submit button is disabled
    const submitBtn = screen.getByRole('button', { name: 'אישור' })
    expect(submitBtn).toBeDisabled()
  })

  it('respects maxLength limit', async () => {
    const handleSubmit = vi.fn()
    render(
      <PinPadModal
        open={true}
        maxLength={3}
        onSubmit={handleSubmit}
        onCancel={vi.fn()}
      />
    )

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: '1' }))
      fireEvent.click(screen.getByRole('button', { name: '2' }))
      fireEvent.click(screen.getByRole('button', { name: '3' }))
      fireEvent.click(screen.getByRole('button', { name: '4' })) // should be ignored
    })

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'אישור' }))
    })
    expect(handleSubmit).toHaveBeenCalledWith('123')
  })

  it('supports physical keyboard input', async () => {
    const handleSubmit = vi.fn()
    render(
      <PinPadModal
        open={true}
        onSubmit={handleSubmit}
        onCancel={vi.fn()}
      />
    )

    await act(async () => {
      fireEvent.keyDown(window, { key: '9' })
      fireEvent.keyDown(window, { key: '8' })
      fireEvent.keyDown(window, { key: 'Enter' })
    })

    expect(handleSubmit).toHaveBeenCalledWith('98')
  })

  it('supports typing alphanumeric characters directly into the input', async () => {
    const handleSubmit = vi.fn()
    render(
      <PinPadModal
        open={true}
        onSubmit={handleSubmit}
        onCancel={vi.fn()}
      />
    )

    const input = screen.getByTestId('pin-input')
    await act(async () => {
      fireEvent.change(input, { target: { value: 'SecretAdmin123' } })
    })

    const submitBtn = screen.getByRole('button', { name: 'אישור' })
    await act(async () => {
      fireEvent.click(submitBtn)
    })

    expect(handleSubmit).toHaveBeenCalledWith('SecretAdmin123')
  })

  it('toggles password visibility with eye button', async () => {
    render(
      <PinPadModal
        open={true}
        mask={true}
        onSubmit={vi.fn()}
        onCancel={vi.fn()}
      />
    )

    const input = screen.getByTestId('pin-input') as HTMLInputElement
    expect(input.type).toBe('password')

    const toggleBtn = screen.getByLabelText('הצג סיסמה')
    await act(async () => {
      fireEvent.click(toggleBtn)
    })

    expect(input.type).toBe('text')
  })

  it('calls onCancel when Escape or cancel button is pressed', async () => {
    const handleCancel = vi.fn()
    render(
      <PinPadModal
        open={true}
        onSubmit={vi.fn()}
        onCancel={handleCancel}
      />
    )

    await act(async () => {
      fireEvent.keyDown(window, { key: 'Escape' })
    })
    expect(handleCancel).toHaveBeenCalledTimes(1)

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'ביטול' }))
    })
    expect(handleCancel).toHaveBeenCalledTimes(2)
  })

  it('toggles built-in alphanumeric keyboard for passport entry', async () => {
    const handleSubmit = vi.fn()
    render(
      <PinPadModal
        open={true}
        mask={false}
        inputDir="ltr"
        allowAlphanumericKeyboard={true}
        onSubmit={handleSubmit}
        onCancel={vi.fn()}
      />
    )

    expect(screen.queryByTestId('pin-alpha-keyboard')).not.toBeInTheDocument()

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: /הזנת אותיות/ }))
    })

    expect(screen.getByTestId('pin-alpha-keyboard')).toBeInTheDocument()

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'A' }))
      fireEvent.click(screen.getByRole('button', { name: '1' }))
      fireEvent.click(screen.getByRole('button', { name: '2' }))
    })

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'אישור' }))
    })

    expect(handleSubmit).toHaveBeenCalledWith('A12')
  })
})
