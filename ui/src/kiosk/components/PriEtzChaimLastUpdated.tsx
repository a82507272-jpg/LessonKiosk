import * as React from 'react'
import { Clock } from 'lucide-react'
import { formatFullHebrewDate, formatRelativeElapsedHebrew } from '@/components/StatusBar/hebrewDate'

function formatAbsoluteDateTime(iso: string): string {
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return 'לא ידוע'
  const { hebrewDate, gregorianFormatted } = formatFullHebrewDate(date)
  const time = date.toLocaleTimeString('he-IL', { hour: '2-digit', minute: '2-digit' })
  return `${hebrewDate} (${gregorianFormatted}), ${time}`
}

export interface PriEtzChaimLastUpdatedProps {
  lastUpdatedUtc?: string | null
  variant: 'banner' | 'card' | 'pill'
}

export const PriEtzChaimLastUpdated: React.FC<PriEtzChaimLastUpdatedProps> = ({
  lastUpdatedUtc,
  variant,
}) => {
  const [nowMs, setNowMs] = React.useState<number>(() => Date.now())

  React.useEffect(() => {
    if (!lastUpdatedUtc) return
    const id = setInterval(() => setNowMs(Date.now()), 1000)
    return () => clearInterval(id)
  }, [lastUpdatedUtc])

  if (!lastUpdatedUtc) return null

  const relative = formatRelativeElapsedHebrew(lastUpdatedUtc, nowMs)
  const absolute = formatAbsoluteDateTime(lastUpdatedUtc)

  if (variant === 'banner') {
    return (
      <div
        data-testid="pec-last-updated"
        className="mx-2 sm:mx-4 mt-2 sm:mt-3 flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-amber-300 bg-gradient-to-l from-amber-50 via-amber-100/80 to-amber-50 px-4 py-2.5 shadow-xs shrink-0"
      >
        <div className="flex items-center gap-2.5 min-w-0">
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-amber-500 text-white shadow-xs">
            <Clock className="h-5 w-5" />
          </div>
          <div className="leading-tight">
            <div className="text-[11px] font-bold text-amber-800/80">עודכן לאחרונה</div>
            <div className="text-sm sm:text-base font-extrabold text-amber-950 tabular-nums">
              {relative}
            </div>
          </div>
        </div>
        <div className="text-xs font-semibold text-amber-900/90 bg-white/70 border border-amber-200/80 rounded-lg px-2.5 py-1">
          {absolute}
        </div>
      </div>
    )
  }

  if (variant === 'pill') {
    return (
      <div
        data-testid="idle-pec-last-updated"
        className="inline-flex items-center gap-2 rounded-full border border-amber-200 bg-amber-50/90 px-3 py-1.5 text-xs text-amber-900 shadow-xs"
      >
        <Clock className="h-3.5 w-3.5 text-amber-600 shrink-0" />
        <span className="font-bold">פרי עץ חיים:</span>
        <span className="tabular-nums font-semibold">{relative}</span>
      </div>
    )
  }

  return (
    <div
      data-testid="main-pec-last-updated"
      className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-amber-50 border border-amber-200/80 px-2.5 py-1 text-[11px] font-semibold text-amber-900"
    >
      <Clock className="h-3.5 w-3.5 text-amber-600 shrink-0" />
      <span className="tabular-nums">עודכן {relative}</span>
    </div>
  )
}
