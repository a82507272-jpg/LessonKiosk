import { Delete, CornerDownLeft, ArrowUp, X } from 'lucide-react'
import { useOnScreenKeyboard } from './KeyboardContext'

const LAYOUTS = {
  he: [
    ['\'', 'ק', 'ר', 'א', 'ט', 'ו', 'ן', 'ם', 'פ', 'backspace'],
    ['ש', 'ד', 'ג', 'כ', 'ע', 'י', 'ח', 'ל', 'ך', 'ף'],
    ['ז', 'ס', 'ב', 'ה', 'נ', 'מ', 'צ', 'ת', 'ץ', 'enter'],
    ['space'],
  ],
  'he-alpha': [
    ['א', 'ב', 'ג', 'ד', 'ה', 'ו', 'ז', 'ח', 'ט', 'backspace'],
    ['י', 'כ', 'ך', 'ל', 'מ', 'ם', 'נ', 'ן', 'ס', 'ע'],
    ['פ', 'ף', 'צ', 'ץ', 'ק', 'ר', 'ש', 'ת', '\'', 'enter'],
    ['space'],
  ],
  en: [
    ['q', 'w', 'e', 'r', 't', 'y', 'u', 'i', 'o', 'p', 'backspace'],
    ['a', 's', 'd', 'f', 'g', 'h', 'j', 'k', 'l'],
    ['shift', 'z', 'x', 'c', 'v', 'b', 'n', 'm', 'enter'],
    ['space'],
  ],
  numeric: [
    ['1', '2', '3'],
    ['4', '5', '6'],
    ['7', '8', '9'],
    ['backspace', '0', 'enter'],
  ],
}

export function OnScreenKeyboard() {
  const {
    isOpen,
    currentLayout,
    isShift,
    switchLayout,
    toggleShift,
    insertChar,
    handleBackspace,
    handleEnter,
    closeKeyboard,
  } = useOnScreenKeyboard()

  if (!isOpen) return null

  const rows = LAYOUTS[currentLayout] || LAYOUTS.he

  return (
    <div
      role="region"
      aria-label="מקלדת מגע"
      className="fixed bottom-0 left-0 right-0 z-[9000] bg-slate-100/95 backdrop-blur-md border-t border-slate-300 shadow-2xl p-3 pb-6 flex flex-col items-center animate-in slide-in-from-bottom duration-200 select-none"
      onMouseDown={(e) => e.preventDefault()}
      onTouchStart={(e) => e.preventDefault()}
      data-testid="on-screen-keyboard"
    >
      {/* Header bar: Tabs & Close button */}
      <div className="w-full max-w-4xl flex items-center justify-between pb-3 px-2">
        <div className="flex items-center gap-1.5 bg-slate-200/90 p-1 rounded-xl border border-slate-300/80">
          <button
            type="button"
            onClick={() => switchLayout('he')}
            className={`px-4 py-1.5 text-sm font-bold rounded-lg transition-all ${
              currentLayout === 'he'
                ? 'bg-primary text-primary-foreground shadow-sm'
                : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            עברית
          </button>
          <button
            type="button"
            onClick={() => switchLayout('he-alpha')}
            className={`px-4 py-1.5 text-sm font-bold rounded-lg transition-all ${
              currentLayout === 'he-alpha'
                ? 'bg-primary text-primary-foreground shadow-sm'
                : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            א-ב
          </button>
          <button
            type="button"
            onClick={() => switchLayout('en')}
            className={`px-4 py-1.5 text-sm font-bold rounded-lg transition-all ${
              currentLayout === 'en'
                ? 'bg-primary text-primary-foreground shadow-sm'
                : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            English
          </button>
          <button
            type="button"
            onClick={() => switchLayout('numeric')}
            className={`px-4 py-1.5 text-sm font-bold rounded-lg transition-all ${
              currentLayout === 'numeric'
                ? 'bg-primary text-primary-foreground shadow-sm'
                : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            123
          </button>
        </div>

        <button
          type="button"
          onClick={closeKeyboard}
          className="flex items-center gap-1 text-slate-600 hover:text-slate-900 bg-slate-200/80 hover:bg-slate-300/80 px-3 py-1.5 rounded-xl border border-slate-300 text-sm font-medium transition-colors"
          title="סגור מקלדת"
        >
          <span>סגור</span>
          <X className="w-4 h-4" />
        </button>
      </div>

      {/* Keys container */}
      <div
        dir={currentLayout === 'he-alpha' ? 'rtl' : 'ltr'}
        data-testid="keyboard-keys-container"
        className={`w-full flex flex-col gap-2 items-center ${
          currentLayout === 'numeric' ? 'max-w-xs' : 'max-w-4xl'
        }`}
      >
        {rows.map((row, rowIdx) => (
          <div key={rowIdx} className="w-full flex justify-center gap-1.5">
            {row.map((key) => {
              if (key === 'space') {
                return (
                  <button
                    key="space"
                    type="button"
                    aria-label="רווח"
                    onClick={() => insertChar(' ')}
                    className="flex-1 max-w-lg h-12 rounded-xl bg-white text-slate-700 font-semibold border border-slate-300/80 hover:bg-slate-50 active:bg-slate-100 active:scale-[0.98] transition-all flex items-center justify-center text-sm shadow-sm"
                  >
                    רווח
                  </button>
                )
              }

              if (key === 'backspace') {
                return (
                  <button
                    key="backspace"
                    type="button"
                    aria-label="מחיקה"
                    title="מחיקה"
                    onClick={handleBackspace}
                    className="w-16 h-12 rounded-xl bg-amber-50 text-amber-700 font-bold border border-amber-200 hover:bg-amber-100 active:bg-amber-200 active:scale-[0.98] transition-all flex items-center justify-center shadow-sm"
                  >
                    <Delete className="w-5 h-5" />
                  </button>
                )
              }

              if (key === 'enter') {
                return (
                  <button
                    key="enter"
                    type="button"
                    aria-label="אישור"
                    onClick={handleEnter}
                    className="w-20 h-12 rounded-xl bg-primary text-primary-foreground font-bold hover:bg-primary/90 active:scale-[0.98] transition-all flex items-center justify-center gap-1 shadow-sm text-sm"
                  >
                    <span>אישור</span>
                    <CornerDownLeft className="w-4 h-4" />
                  </button>
                )
              }

              if (key === 'shift') {
                return (
                  <button
                    key="shift"
                    type="button"
                    aria-label="Shift"
                    title="Shift"
                    onClick={toggleShift}
                    className={`w-16 h-12 rounded-xl font-bold border active:scale-[0.98] transition-all flex items-center justify-center shadow-sm text-sm ${
                      isShift
                        ? 'bg-primary text-primary-foreground border-primary'
                        : 'bg-slate-200 text-slate-700 border-slate-300 hover:bg-slate-300'
                    }`}
                  >
                    <ArrowUp className="w-4 h-4" />
                  </button>
                )
              }

              const displayChar =
                currentLayout === 'en'
                  ? isShift
                    ? key.toUpperCase()
                    : key.toLowerCase()
                  : key

              return (
                <button
                  key={key}
                  type="button"
                  onClick={() => insertChar(displayChar)}
                  className={`h-12 rounded-xl bg-white text-slate-800 font-bold border border-slate-300/80 hover:bg-slate-50 active:bg-slate-100 active:scale-[0.98] transition-all flex items-center justify-center text-lg shadow-sm ${
                    currentLayout === 'numeric'
                      ? 'flex-1 text-2xl h-14'
                      : 'w-11 sm:w-12'
                  }`}
                >
                  {displayChar}
                </button>
              )
            })}
          </div>
        ))}
      </div>
    </div>
  )
}
