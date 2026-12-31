import { describe, it, expect } from 'vitest'
import { toHebrewGematriya, formatFullHebrewDate, formatCleanHebrewDateForFolder } from '../hebrewDate'

describe('hebrewDate utility', () => {
  it('converts numbers to Hebrew Gematriya with Gershayim', () => {
    expect(toHebrewGematriya(1)).toBe("א'")
    expect(toHebrewGematriya(4)).toBe("ד'")
    expect(toHebrewGematriya(10)).toBe("י'")
    expect(toHebrewGematriya(14)).toBe('י"ד')
    expect(toHebrewGematriya(15)).toBe('ט"ו')
    expect(toHebrewGematriya(16)).toBe('ט"ז')
    expect(toHebrewGematriya(17)).toBe('י"ז')
    expect(toHebrewGematriya(18)).toBe('י"ח')
    expect(toHebrewGematriya(20)).toBe("כ'")
    expect(toHebrewGematriya(30)).toBe("ל'")
    expect(toHebrewGematriya(787)).toBe('תשפ"ז')
  })

  it('handles zero and negative gracefully', () => {
    expect(toHebrewGematriya(0)).toBe('')
    expect(toHebrewGematriya(-5)).toBe('')
  })

  it('formats full Hebrew date with valid parts', () => {
    const testDate = new Date('2026-10-16T12:00:00Z')
    const result = formatFullHebrewDate(testDate)
    expect(result.hebrewDate).toBeTruthy()
    expect(result.gregorianFormatted).toBe('16/10/2026')
    // Should contain Hebrew letters
    expect(/[\u0590-\u05FF]/.test(result.hebrewDate)).toBe(true)
  })

  it('formats clean Windows-safe Hebrew folder date without quotes or slashes', () => {
    const clean = formatCleanHebrewDateForFolder(new Date('2026-10-16T12:00:00Z'))
    expect(clean).toBeTruthy()
    expect(clean).not.toMatch(/['"\u05F3\u05F4\\/<>:|?*]/)
  })
})
