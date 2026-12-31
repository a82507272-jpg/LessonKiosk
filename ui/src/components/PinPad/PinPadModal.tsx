import * as React from 'react'
import { Delete, Eye, EyeOff, Keyboard, Lock, X } from 'lucide-react'
import { Button } from '@/components/ui/button'

export interface PinPadModalProps {
  open: boolean
  title?: string
  subtitle?: string
  placeholder?: string
  submitText?: string
  cancelText?: string
  maxLength?: number
  mask?: boolean
  inputDir?: 'ltr' | 'rtl'
  emptyErrorMessage?: string
  icon?: React.ReactNode
  allowAlphanumericKeyboard?: boolean
  error?: string | null
  onSubmit: (pin: string) => void | Promise<void>
  onCancel: () => void
}

export function PinPadModal({
  open,
  title = 'הזן סיסמה',
  subtitle,
  placeholder = '••••',
  submitText = 'אישור',
  cancelText = 'ביטול',
  maxLength = 20,
  mask = true,
  inputDir,
  emptyErrorMessage = 'אנא הזן סיסמה',
  icon,
  allowAlphanumericKeyboard = false,
  error = null,
  onSubmit,
  onCancel,
}: PinPadModalProps) {
  const [pin, setPin] = React.useState<string>('')
  const pinRef = React.useRef<string>('')
  pinRef.current = pin

  const inputRef = React.useRef<HTMLInputElement>(null)
  const [showPassword, setShowPassword] = React.useState<boolean>(!mask)
  const [useLetterKeyboard, setUseLetterKeyboard] = React.useState<boolean>(false)
  const [isSubmitting, setIsSubmitting] = React.useState<boolean>(false)
  const [localError, setLocalError] = React.useState<string | null>(null)
  const [isShaking, setIsShaking] = React.useState<boolean>(false)

  // Reset PIN & focus when modal opens
  React.useEffect(() => {
    if (open) {
      setPin('')
      pinRef.current = ''
      setLocalError(null)
      setIsSubmitting(false)
      setIsShaking(false)
      setShowPassword(!mask)
      setUseLetterKeyboard(false)

      const timer = setTimeout(() => {
        inputRef.current?.focus()
      }, 50)
      return () => clearTimeout(timer)
    }
  }, [open, mask])

  // Watch for external error change to trigger shake
  React.useEffect(() => {
    if (error) {
      setLocalError(error)
      setIsShaking(true)
      const timer = setTimeout(() => setIsShaking(false), 500)
      return () => clearTimeout(timer)
    }
  }, [error])

  const appendChar = React.useCallback(
    (char: string) => {
      if (pinRef.current.length < maxLength) {
        pinRef.current = pinRef.current + char
        setPin(pinRef.current)
        setLocalError(null)
      }
    },
    [maxLength]
  )

  const removeLastChar = React.useCallback(() => {
    pinRef.current = pinRef.current.slice(0, -1)
    setPin(pinRef.current)
    setLocalError(null)
  }, [])

  const clearAll = React.useCallback(() => {
    pinRef.current = ''
    setPin('')
    setLocalError(null)
  }, [])

  const handleSubmit = React.useCallback(async () => {
    if (isSubmitting) return
    const currentPin = pinRef.current
    if (!currentPin) {
      setLocalError(emptyErrorMessage)
      setIsShaking(true)
      setTimeout(() => setIsShaking(false), 500)
      inputRef.current?.focus()
      return
    }

    try {
      setIsSubmitting(true)
      await onSubmit(currentPin)
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'סיסמה שגויה'
      setLocalError(msg)
      setIsShaking(true)
      setTimeout(() => setIsShaking(false), 500)
      inputRef.current?.focus()
    } finally {
      setIsSubmitting(false)
    }
  }, [isSubmitting, onSubmit, emptyErrorMessage])

  // Global keyboard listeners for Enter, Escape, or when focus is outside the input
  React.useEffect(() => {
    if (!open) return

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.defaultPrevented) return
      if (e.ctrlKey || e.altKey || e.metaKey) return

      if (e.key === 'Escape') {
        e.preventDefault()
        onCancel()
      } else if (e.key === 'Enter') {
        e.preventDefault()
        handleSubmit()
      } else if (e.target !== inputRef.current) {
        if (e.key === 'Backspace') {
          e.preventDefault()
          removeLastChar()
          inputRef.current?.focus()
        } else if (e.key.length === 1) {
          e.preventDefault()
          appendChar(e.key)
          inputRef.current?.focus()
        }
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [open, appendChar, removeLastChar, handleSubmit, onCancel])

  if (!open) return null

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="pin-modal-title"
      className="fixed inset-0 z-[10000] flex items-center justify-center p-4 select-none"
      data-testid="pin-pad-modal"
    >
      {/* Backdrop */}
      <div
        className="fixed inset-0 bg-slate-900/40 backdrop-blur-sm transition-opacity animate-in fade-in duration-200 pin-modal-overlay"
        onClick={onCancel}
      />

      {/* Dialog box */}
      <div
        className={`relative z-10 w-full ${
          useLetterKeyboard ? 'max-w-lg' : 'max-w-sm'
        } rounded-3xl border border-slate-200 bg-white p-6 shadow-2xl transition-all flex flex-col items-center ${
          isShaking ? 'animate-bounce' : 'animate-in zoom-in-95 duration-200'
        }`}
      >
        {/* Close Button */}
        <button
          type="button"
          onClick={onCancel}
          className="absolute left-4 top-4 rounded-xl p-2 text-slate-400 hover:bg-slate-100 hover:text-slate-700 transition-colors"
          aria-label="סגירה"
        >
          <X className="w-5 h-5" />
        </button>

        {/* Icon & Title */}
        <div className="w-12 h-12 rounded-2xl bg-blue-50 text-blue-600 border border-blue-100 flex items-center justify-center mb-3 shadow-inner">
          {icon ?? <Lock className="w-6 h-6" />}
        </div>

        <h3 id="pin-modal-title" className="text-xl font-bold text-slate-900 text-center tracking-tight">
          {title}
        </h3>

        {subtitle && (
          <p className="mt-1 text-sm text-slate-500 text-center leading-relaxed max-w-xs">
            {subtitle}
          </p>
        )}

        {/* PIN / Password Input Field */}
        <div className="w-full my-4">
          <div className="relative flex items-center">
            <input
              ref={inputRef}
              data-testid="pin-input"
              type={showPassword ? 'text' : 'password'}
              dir={inputDir}
              data-keyboard={useLetterKeyboard ? 'en' : undefined}
              value={pin}
              onChange={(e) => {
                const val = e.target.value.slice(0, maxLength)
                pinRef.current = val
                setPin(val)
                setLocalError(null)
              }}
              onKeyDown={(e) => {
                if (e.key === 'Enter') {
                  e.preventDefault()
                  handleSubmit()
                } else if (e.key === 'Escape') {
                  e.preventDefault()
                  onCancel()
                }
              }}
              placeholder={placeholder}
              maxLength={maxLength}
              autoFocus
              className={`h-14 w-full rounded-2xl border-2 bg-slate-50 px-12 text-center text-2xl font-bold tracking-widest text-slate-900 placeholder:text-slate-300 placeholder:font-normal placeholder:tracking-normal focus:border-blue-600 focus:bg-white focus:outline-none transition-all shadow-inner ${
                localError
                  ? 'border-red-500 text-red-600 focus:border-red-500 bg-red-50/50'
                  : 'border-slate-200 text-slate-800'
              }`}
            />
            {/* Eye toggle button (only when masked) */}
            {mask && (
              <button
                type="button"
                onClick={() => {
                  setShowPassword((prev) => !prev)
                  inputRef.current?.focus()
                }}
                tabIndex={-1}
                className="absolute left-3 p-1.5 text-slate-400 hover:text-slate-600 rounded-lg transition-colors"
                title={showPassword ? 'הסתר סיסמה' : 'הצג סיסמה'}
                aria-label={showPassword ? 'הסתר סיסמה' : 'הצג סיסמה'}
              >
                {showPassword ? <EyeOff className="w-5 h-5" /> : <Eye className="w-5 h-5" />}
              </button>
            )}
          </div>

          {allowAlphanumericKeyboard && (
            <div className="mt-2 flex justify-center">
              <button
                type="button"
                onClick={() => {
                  setUseLetterKeyboard((prev) => !prev)
                  setTimeout(() => inputRef.current?.focus(), 20)
                }}
                className={`inline-flex items-center gap-1.5 px-3 py-1 rounded-lg text-xs font-semibold border transition-colors ${
                  useLetterKeyboard
                    ? 'bg-blue-50 text-blue-700 border-blue-200'
                    : 'bg-slate-50 text-slate-600 border-slate-200 hover:bg-slate-100'
                }`}
              >
                <Keyboard className="w-3.5 h-3.5" />
                <span>{useLetterKeyboard ? 'מקלדת אותיות פעילה (דרכון)' : 'הזנת אותיות (דרכון)'}</span>
              </button>
            </div>
          )}

          {localError && (
            <p className="mt-1.5 text-center text-xs font-semibold text-red-500 animate-in fade-in">
              {localError}
            </p>
          )}
        </div>

        {/* Built-in Alphanumeric Touch Keyboard (for passports) OR 3x4 Numpad */}
        {allowAlphanumericKeyboard && useLetterKeyboard ? (
          <div dir="ltr" className="w-full space-y-2" data-testid="pin-alpha-keyboard">
            {[
              ['1', '2', '3', '4', '5', '6', '7', '8', '9', '0'],
              ['Q', 'W', 'E', 'R', 'T', 'Y', 'U', 'I', 'O', 'P'],
              ['A', 'S', 'D', 'F', 'G', 'H', 'J', 'K', 'L'],
              ['Z', 'X', 'C', 'V', 'B', 'N', 'M'],
            ].map((row, rowIdx) => (
              <div key={rowIdx} className="flex justify-center gap-1.5">
                {row.map((key) => (
                  <button
                    key={key}
                    type="button"
                    onClick={() => {
                      appendChar(key)
                      inputRef.current?.focus()
                    }}
                    className="h-11 min-w-[34px] flex-1 max-w-[44px] rounded-xl bg-slate-50 text-base font-bold text-slate-800 border border-slate-200 hover:bg-blue-50 hover:border-blue-200 hover:text-blue-600 active:bg-blue-100 active:scale-[0.96] transition-all flex items-center justify-center shadow-xs"
                  >
                    {key}
                  </button>
                ))}
                {rowIdx === 3 && (
                  <>
                    <button
                      type="button"
                      onClick={() => {
                        clearAll()
                        inputRef.current?.focus()
                      }}
                      className="h-11 px-3 rounded-xl bg-slate-100 text-xs font-bold text-slate-600 border border-slate-200 hover:bg-slate-200 active:scale-[0.96] transition-all"
                      title="נקה הכל"
                      aria-label="נקה הכל"
                    >
                      C
                    </button>
                    <button
                      type="button"
                      onClick={() => {
                        removeLastChar()
                        inputRef.current?.focus()
                      }}
                      className="h-11 px-3 rounded-xl bg-amber-50 text-amber-600 border border-amber-200 hover:bg-amber-100 active:scale-[0.96] transition-all flex items-center justify-center"
                      title="מחק תו אחרון"
                      aria-label="מחק תו אחרון"
                    >
                      <Delete className="w-5 h-5" />
                    </button>
                  </>
                )}
              </div>
            ))}
          </div>
        ) : (
        <div dir="ltr" className="grid grid-cols-3 gap-2.5 w-full">
          {['1', '2', '3', '4', '5', '6', '7', '8', '9'].map((digit) => (
            <button
              key={digit}
              type="button"
              data-val={digit}
              onClick={() => {
                appendChar(digit)
                inputRef.current?.focus()
              }}
              className="pin-btn h-14 rounded-2xl bg-slate-50 text-2xl font-bold text-slate-800 border border-slate-200 hover:bg-blue-50 hover:border-blue-200 hover:text-blue-600 active:bg-blue-100 active:scale-[0.96] transition-all flex items-center justify-center shadow-sm"
            >
              {digit}
            </button>
          ))}

          {/* Clear button */}
          <button
            type="button"
            onClick={() => {
              clearAll()
              inputRef.current?.focus()
            }}
            className="h-14 rounded-2xl bg-slate-100 text-base font-bold text-slate-500 border border-slate-200 hover:bg-slate-200 hover:text-slate-800 active:scale-[0.96] transition-all flex items-center justify-center"
            title="נקה הכל"
            aria-label="נקה הכל"
          >
            C
          </button>

          {/* 0 digit */}
          <button
            type="button"
            data-val="0"
            onClick={() => {
              appendChar('0')
              inputRef.current?.focus()
            }}
            className="pin-btn h-14 rounded-2xl bg-slate-50 text-2xl font-bold text-slate-800 border border-slate-200 hover:bg-blue-50 hover:border-blue-200 hover:text-blue-600 active:bg-blue-100 active:scale-[0.96] transition-all flex items-center justify-center shadow-sm"
          >
            0
          </button>

          {/* Backspace button */}
          <button
            type="button"
            onClick={() => {
              removeLastChar()
              inputRef.current?.focus()
            }}
            className="h-14 rounded-2xl bg-amber-50 text-xl font-bold text-amber-600 border border-amber-200 hover:bg-amber-100 hover:text-amber-700 active:scale-[0.96] transition-all flex items-center justify-center"
            title="מחק תו אחרון"
            aria-label="מחק תו אחרון"
          >
            <Delete className="w-6 h-6" />
          </button>
        </div>
        )}

        {/* Action Buttons Row */}
        <div className="grid grid-cols-2 gap-3 w-full mt-5">
          <Button
            type="button"
            variant="outline"
            size="lg"
            onClick={onCancel}
            className="w-full text-slate-700 border-slate-200 bg-white hover:bg-slate-100 hover:text-slate-900 rounded-xl font-medium"
          >
            {cancelText}
          </Button>
          <Button
            id="pin-modal-btn-submit"
            type="button"
            variant="default"
            size="lg"
            onClick={handleSubmit}
            disabled={isSubmitting || !pin}
            className="w-full font-bold shadow-lg shadow-blue-500/20 bg-blue-600 hover:bg-blue-700 text-white rounded-xl"
          >
            {isSubmitting ? 'מאמת...' : submitText}
          </Button>
        </div>
      </div>
    </div>
  )
}
