/**
 * Converts a number to traditional Hebrew letters (Gematriya) with Gershayim.
 * Examples: 4 -> ד', 15 -> ט"ו, 16 -> ט"ז, 787 -> תשפ"ז.
 */
export function toHebrewGematriya(num: number): string {
  if (!num || num <= 0) return ''

  const tensAndUnits = num % 100
  let special = ''
  let rem = num

  if (tensAndUnits === 15) {
    special = 'טו'
    rem = Math.floor(num / 100) * 100
  } else if (tensAndUnits === 16) {
    special = 'טז'
    rem = Math.floor(num / 100) * 100
  }

  const values: [number, string][] = [
    [400, 'ת'],
    [300, 'ש'],
    [200, 'ר'],
    [100, 'ק'],
    [90, 'צ'],
    [80, 'פ'],
    [70, 'ע'],
    [60, 'ס'],
    [50, 'נ'],
    [40, 'מ'],
    [30, 'ל'],
    [20, 'כ'],
    [10, 'י'],
    [9, 'ט'],
    [8, 'ח'],
    [7, 'ז'],
    [6, 'ו'],
    [5, 'ה'],
    [4, 'ד'],
    [3, 'ג'],
    [2, 'ב'],
    [1, 'א'],
  ]

  let letters = ''
  for (const [val, char] of values) {
    while (rem >= val) {
      letters += char
      rem -= val
    }
  }

  letters += special

  if (letters.length === 1) {
    return letters + "'"
  } else if (letters.length > 1) {
    return letters.slice(0, -1) + '"' + letters.slice(-1)
  }
  return letters
}

export interface FormattedHebrewDate {
  hebrewDate: string
  gregorianFormatted: string
}

/**
 * Formats a Date object as a full Hebrew date in Hebrew letters only.
 * E.g.: "ד' תשרי תשפ"ז"
 */
export function formatFullHebrewDate(date: Date = new Date()): FormattedHebrewDate {
  const gregDay = String(date.getDate()).padStart(2, '0')
  const gregMonth = String(date.getMonth() + 1).padStart(2, '0')
  const gregYear = date.getFullYear()
  const gregorianFormatted = `${gregDay}/${gregMonth}/${gregYear}`

  try {
    const formatter = new Intl.DateTimeFormat('he-IL-u-ca-hebrew', {
      day: 'numeric',
      month: 'long',
      year: 'numeric',
    })
    const parts = formatter.formatToParts(date)
    let day = 0
    let month = ''
    let year = 0

    for (const p of parts) {
      if (p.type === 'day') day = parseInt(p.value, 10)
      if (p.type === 'month') month = p.value
      if (p.type === 'year') year = parseInt(p.value, 10)
    }

    const dayHeb = toHebrewGematriya(day)
    const yearHeb = toHebrewGematriya(year % 1000)

    if (dayHeb && month && yearHeb) {
      return {
        hebrewDate: `${dayHeb} ${month} ${yearHeb}`,
        gregorianFormatted,
      }
    }
  } catch (err) {
    console.warn('Could not format Hebrew date with Intl:', err)
  }

  return {
    hebrewDate: gregorianFormatted,
    gregorianFormatted,
  }
}

/**
 * Formats a Date object as a Windows-safe Hebrew folder name without quotes, geresh, or slashes.
 * E.g.: "כא טבת תשפז", "יד אדר א תשפז", or fallback "04-10-2026".
 */
export function formatCleanHebrewDateForFolder(date: Date = new Date()): string {
  const { hebrewDate } = formatFullHebrewDate(date)
  return hebrewDate
    .replace(/['"\u05F3\u05F4]/g, '')
    .replace(/[\\/]+/g, '-')
    .replace(/[<>:|?*]/g, '')
    .replace(/\s+/g, ' ')
    .trim()
}

/**
 * Formats elapsed time since a past ISO timestamp with live seconds granularity.
 * E.g.: "לפני 12 שניות", "לפני 4 דק׳ ו-09 שנ׳", "לפני 2 שע׳, 15 דק׳ ו-03 שנ׳".
 */
export function formatRelativeElapsedHebrew(iso?: string | null, nowMs: number = Date.now()): string {
  if (!iso) return 'לא ידוע'
  const ts = new Date(iso).getTime()
  if (Number.isNaN(ts)) return 'לא ידוע'

  const totalSec = Math.max(0, Math.floor((nowMs - ts) / 1000))
  const days = Math.floor(totalSec / 86400)
  const hours = Math.floor((totalSec % 86400) / 3600)
  const minutes = Math.floor((totalSec % 3600) / 60)
  const seconds = totalSec % 60
  const pad = (n: number) => String(n).padStart(2, '0')

  if (days >= 1) {
    return `לפני ${days === 1 ? 'יום' : `${days} ימים`}, ${hours} שע׳, ${pad(minutes)} דק׳ ו-${pad(seconds)} שנ׳`
  }
  if (hours >= 1) {
    return `לפני ${hours} שע׳, ${pad(minutes)} דק׳ ו-${pad(seconds)} שנ׳`
  }
  if (minutes >= 1) {
    return `לפני ${minutes} דק׳ ו-${pad(seconds)} שנ׳`
  }
  return `לפני ${seconds} שניות`
}
