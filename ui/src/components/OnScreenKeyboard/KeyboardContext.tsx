import * as React from 'react'

export type KeyboardLayout = 'he' | 'he-alpha' | 'en' | 'numeric'

export interface KeyboardContextValue {
  isOpen: boolean
  currentLayout: KeyboardLayout
  isShift: boolean
  activeInput: HTMLInputElement | HTMLTextAreaElement | null
  openKeyboard: (
    input?: HTMLInputElement | HTMLTextAreaElement | null,
    options?: { layout?: KeyboardLayout }
  ) => void
  closeKeyboard: () => void
  switchLayout: (layout: KeyboardLayout) => void
  toggleShift: () => void
  insertChar: (char: string) => void
  handleBackspace: () => void
  handleEnter: () => void
}

const KeyboardContext = React.createContext<KeyboardContextValue | null>(null)

export function useOnScreenKeyboard() {
  const context = React.useContext(KeyboardContext)
  if (!context) {
    throw new Error('useOnScreenKeyboard must be used within a KeyboardProvider')
  }
  return context
}

export function KeyboardProvider({ children }: { children: React.ReactNode }) {
  const [isOpen, setIsOpen] = React.useState<boolean>(false)
  const [currentLayout, setCurrentLayout] = React.useState<KeyboardLayout>('he')
  const [isShift, setIsShift] = React.useState<boolean>(false)
  const [activeInput, setActiveInput] = React.useState<HTMLInputElement | HTMLTextAreaElement | null>(null)

  const openKeyboard = React.useCallback(
    (
      input?: HTMLInputElement | HTMLTextAreaElement | null,
      options?: { layout?: KeyboardLayout }
    ) => {
      if (input) {
        setActiveInput((prevActive) => {
          // If already open for this exact input and no explicit layout forced, keep existing layout
          if (prevActive === input && !options?.layout) {
            return prevActive
          }
          const preferredLayout =
            options?.layout ||
            (input.type === 'number' || input.dataset.keyboard === 'numeric' ? 'numeric' : 'he')
          setCurrentLayout(preferredLayout)
          return input
        })
      } else if (options?.layout) {
        setCurrentLayout(options.layout)
      }
      setIsOpen(true)
    },
    []
  )

  const closeKeyboard = React.useCallback(() => {
    setIsOpen(false)
    if (activeInput && document.activeElement === activeInput) {
      activeInput.blur()
    }
    setActiveInput(null)
  }, [activeInput])

  const switchLayout = React.useCallback((layout: KeyboardLayout) => {
    setCurrentLayout(layout)
  }, [])

  const toggleShift = React.useCallback(() => {
    setIsShift((prev) => !prev)
  }, [])

  // Safely sets value on input so that React state updates
  const setInputValue = React.useCallback(
    (input: HTMLInputElement | HTMLTextAreaElement, nextVal: string, nextCursor: number) => {
      const prototype =
        input instanceof HTMLTextAreaElement
          ? window.HTMLTextAreaElement.prototype
          : window.HTMLInputElement.prototype

      const descriptor = Object.getOwnPropertyDescriptor(prototype, 'value')
      if (descriptor?.set) {
        descriptor.set.call(input, nextVal)
      } else {
        input.value = nextVal
      }

      input.selectionStart = nextCursor
      input.selectionEnd = nextCursor
      input.dispatchEvent(new Event('input', { bubbles: true }))
      input.dispatchEvent(new Event('change', { bubbles: true }))
    },
    []
  )

  const insertChar = React.useCallback(
    (char: string) => {
      if (!activeInput) return
      const input = activeInput
      const start = input.selectionStart ?? input.value.length
      const end = input.selectionEnd ?? input.value.length
      const currentVal = input.value

      const nextVal = currentVal.substring(0, start) + char + currentVal.substring(end)
      const nextCursor = start + char.length

      setInputValue(input, nextVal, nextCursor)
      input.focus()
    },
    [activeInput, setInputValue]
  )

  const handleBackspace = React.useCallback(() => {
    if (!activeInput) return
    const input = activeInput
    const start = input.selectionStart ?? input.value.length
    const end = input.selectionEnd ?? input.value.length
    const currentVal = input.value

    if (start === end) {
      if (start > 0) {
        const nextVal = currentVal.substring(0, start - 1) + currentVal.substring(end)
        const nextCursor = start - 1
        setInputValue(input, nextVal, nextCursor)
      }
    } else {
      const nextVal = currentVal.substring(0, start) + currentVal.substring(end)
      const nextCursor = start
      setInputValue(input, nextVal, nextCursor)
    }
    input.focus()
  }, [activeInput, setInputValue]
  )

  const handleEnter = React.useCallback(() => {
    if (activeInput) {
      activeInput.dispatchEvent(
        new KeyboardEvent('keydown', {
          key: 'Enter',
          code: 'Enter',
          bubbles: true,
        })
      )
    }
    closeKeyboard()
  }, [activeInput, closeKeyboard])

  // Global document listeners: auto-open on input focus, close on Escape or tap outside
  React.useEffect(() => {
    const handleFocusIn = (e: FocusEvent) => {
      const target = e.target as HTMLElement | null
      if (!target) return
      if (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA') {
        const inputEl = target as HTMLInputElement | HTMLTextAreaElement
        // Ignore inputs inside PIN Pad modal or marked to ignore virtual keyboard
        if (inputEl.closest('[data-testid="pin-pad-modal"]') || inputEl.dataset.noVirtualKeyboard === 'true') {
          return
        }
        // Ignore non-textual inputs (range sliders, file, checkbox, radio, button, submit, color)
        const ignoredTypes = ['file', 'checkbox', 'radio', 'range', 'button', 'submit', 'reset', 'color']
        if (inputEl.tagName === 'INPUT' && ignoredTypes.includes((inputEl as HTMLInputElement).type)) {
          return
        }
        openKeyboard(inputEl)
      }
    }

    const handlePointerDown = (e: MouseEvent | TouchEvent) => {
      const target = e.target as HTMLElement | null
      if (!target) return

      // Ignore if clicking inside the on-screen keyboard
      if (
        target.closest('[data-testid="on-screen-keyboard"]') ||
        target.closest('[role="region"][aria-label="מקלדת מגע"]')
      ) {
        return
      }

      // Ignore if clicking on an input or textarea
      if (
        target.tagName === 'INPUT' ||
        target.tagName === 'TEXTAREA' ||
        target.closest('input') ||
        target.closest('textarea')
      ) {
        return
      }

      // Ignore clicks on PIN pad buttons
      if (target.closest('[data-testid="pin-pad-modal"]')) {
        return
      }

      closeKeyboard()
    }

    const handleFocusOut = (e: FocusEvent) => {
      const related = e.relatedTarget as HTMLElement | null
      if (related && (related.tagName === 'INPUT' || related.tagName === 'TEXTAREA')) {
        return
      }
      setTimeout(() => {
        const active = document.activeElement
        if (!active || (active.tagName !== 'INPUT' && active.tagName !== 'TEXTAREA')) {
          closeKeyboard()
        }
      }, 80)
    }

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && isOpen) {
        closeKeyboard()
      }
    }

    document.addEventListener('focusin', handleFocusIn)
    document.addEventListener('focusout', handleFocusOut)
    document.addEventListener('mousedown', handlePointerDown)
    document.addEventListener('touchstart', handlePointerDown, { passive: true })
    document.addEventListener('keydown', handleKeyDown)

    return () => {
      document.removeEventListener('focusin', handleFocusIn)
      document.removeEventListener('focusout', handleFocusOut)
      document.removeEventListener('mousedown', handlePointerDown)
      document.removeEventListener('touchstart', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [isOpen, openKeyboard, closeKeyboard])

  return (
    <KeyboardContext.Provider
      value={{
        isOpen,
        currentLayout,
        isShift,
        activeInput,
        openKeyboard,
        closeKeyboard,
        switchLayout,
        toggleShift,
        insertChar,
        handleBackspace,
        handleEnter,
      }}
    >
      {children}
    </KeyboardContext.Provider>
  )
}
