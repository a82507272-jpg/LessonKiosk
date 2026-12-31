import { render, screen, fireEvent } from '@testing-library/react'
import { describe, it, expect } from 'vitest'
import { KeyboardProvider, useOnScreenKeyboard } from '../KeyboardContext'
import { OnScreenKeyboard } from '../OnScreenKeyboard'

function TestApp() {
  const { openKeyboard } = useOnScreenKeyboard()

  return (
    <div>
      <input
        data-testid="test-input"
        type="text"
        onFocus={(e) => openKeyboard(e.target)}
      />
      <OnScreenKeyboard />
    </div>
  )
}

describe('OnScreenKeyboard Component', () => {
  it('opens when input is focused', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    expect(screen.queryByTestId('on-screen-keyboard')).not.toBeInTheDocument()

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)

    expect(screen.getByTestId('on-screen-keyboard')).toBeInTheDocument()
  })

  it('does not open keyboard when a range input is focused', () => {
    render(
      <KeyboardProvider>
        <input data-testid="range-input" type="range" />
        <OnScreenKeyboard />
      </KeyboardProvider>
    )

    const range = screen.getByTestId('range-input')
    fireEvent.focusIn(range)

    expect(screen.queryByTestId('on-screen-keyboard')).not.toBeInTheDocument()
  })

  it('types characters into the active input and respects backspace', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)

    // Default layout is Hebrew, let's switch to English
    const enTab = screen.getByRole('button', { name: 'English' })
    fireEvent.click(enTab)

    const keyA = screen.getByRole('button', { name: 'a' })
    fireEvent.click(keyA)
    expect(input.value).toBe('a')

    const keyB = screen.getByRole('button', { name: 'b' })
    fireEvent.click(keyB)
    expect(input.value).toBe('ab')

    // Backspace
    const backspaceBtn = screen.getByTitle('מחיקה')
    fireEvent.click(backspaceBtn)
    expect(input.value).toBe('a')
  })

  it('toggles Shift in English layout', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)

    fireEvent.click(screen.getByRole('button', { name: 'English' }))
    expect(screen.getByRole('button', { name: 'a' })).toBeInTheDocument()

    // Toggle Shift
    const shiftBtn = screen.getByRole('button', { name: 'Shift' })
    fireEvent.click(shiftBtn)

    expect(screen.getByRole('button', { name: 'A' })).toBeInTheDocument()
  })

  it('switches to numeric layout and types digits', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)

    fireEvent.click(screen.getByRole('button', { name: '123' }))
    const key5 = screen.getByRole('button', { name: '5' })
    fireEvent.click(key5)

    expect(input.value).toBe('5')
  })

  it('closes when close button is clicked', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)
    expect(screen.getByTestId('on-screen-keyboard')).toBeInTheDocument()

    const closeBtn = screen.getByTitle('סגור מקלדת')
    fireEvent.click(closeBtn)

    expect(screen.queryByTestId('on-screen-keyboard')).not.toBeInTheDocument()
  })

  it('renders keys container with dir="ltr" to prevent RTL flipping', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)

    const keysContainer = screen.getByTestId('keyboard-keys-container')
    expect(keysContainer).toHaveAttribute('dir', 'ltr')
  })

  it('types apostrophe in Hebrew layout', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)

    // Default layout is Hebrew, click the apostrophe key
    const apostropheKey = screen.getByRole('button', { name: "'" })
    fireEvent.click(apostropheKey)
    expect(input.value).toBe("'")
  })

  it('switches to RTL alphabetical Hebrew layout with final letters adjacent to base letters', () => {
    render(
      <KeyboardProvider>
        <TestApp />
      </KeyboardProvider>
    )

    const input = screen.getByTestId('test-input') as HTMLInputElement
    fireEvent.focus(input)

    fireEvent.click(screen.getByRole('button', { name: 'א-ב' }))

    const keysContainer = screen.getByTestId('keyboard-keys-container')
    expect(keysContainer).toHaveAttribute('dir', 'rtl')

    const keyLabels = Array.from(keysContainer.querySelectorAll('button')).map((b) => b.textContent?.trim())
    expect(keyLabels.indexOf('א')).toBeLessThan(keyLabels.indexOf('ב'))
    expect(keyLabels.indexOf('ך')).toBe(keyLabels.indexOf('כ') + 1)
    expect(keyLabels.indexOf('ם')).toBe(keyLabels.indexOf('מ') + 1)
    expect(keyLabels.indexOf('ן')).toBe(keyLabels.indexOf('נ') + 1)
    expect(keyLabels.indexOf('ף')).toBe(keyLabels.indexOf('פ') + 1)
    expect(keyLabels.indexOf('ץ')).toBe(keyLabels.indexOf('צ') + 1)

    fireEvent.click(screen.getByRole('button', { name: 'א' }))
    fireEvent.click(screen.getByRole('button', { name: 'ב' }))
    expect(input.value).toBe('אב')
  })
})

