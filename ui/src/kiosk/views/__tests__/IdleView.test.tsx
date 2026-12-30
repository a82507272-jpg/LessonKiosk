import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen, fireEvent } from '@testing-library/react'
import * as React from 'react'
import { IdleView } from '../IdleView'
import { useKioskStore } from '@/kiosk/store/useKioskStore'

// Mock useKioskStore
vi.mock('@/kiosk/store/useKioskStore', () => ({
  useKioskStore: vi.fn(),
}))

describe('IdleView Component', () => {
  const mockSwitchView = vi.fn()
  const mockToggleDevDrives = vi.fn()
  const mockAdminTrigger = vi.fn()

  const defaultMockState = {
    appConfig: {
      studioName: 'שמעתא - מאגר השיעורים',
      idlePromptText: 'חבר כונן USB כדי להתחיל בהעתקת שיעורים',
      logoPath: '/assets/crest.png',
      idleAnnouncementEnabled: false,
      idleAnnouncementTitle: 'הודעת מערכת',
      idleAnnouncementContent: '',
      idleAnnouncementType: 'none',
    },
    isDevMode: false,
    toggleDevDrives: mockToggleDevDrives,
    connectedDrives: [],
    selectedDrive: null,
    switchView: mockSwitchView,
  }

  beforeEach(() => {
    vi.clearAllMocks()
    vi.mocked(useKioskStore).mockReturnValue(defaultMockState as any)
  })

  it('renders triple emblem banner with correct image paths and alts', () => {
    render(<IdleView onAdminTrigger={mockAdminTrigger} />)

    // 1. Ateret Shlomo crest
    const ateretImg = screen.getByAltText('ישיבת עטרת שלמה')
    expect(ateretImg).toBeDefined()
    expect(ateretImg.getAttribute('src')).toBe('/assets/ateret-shlomo-crest.png')

    // 2. Main Shma'ata emblem with .crest-large-img class
    const crestImg = screen.getByAltText('שמעתא - מערכת שיעורי תורה')
    expect(crestImg).toBeDefined()
    expect(crestImg.classList.contains('crest-large-img')).toBe(true)
    expect(crestImg.getAttribute('src')).toBe('/assets/crest.png')

    // 3. Zichron Yehuda dedication plaque
    const zichronImg = screen.getByAltText('זכרון יהודה - לעילוי נשמת יהודה ב"ר דוד שמואל ז"ל')
    expect(zichronImg).toBeDefined()
    expect(zichronImg.getAttribute('src')).toBe('/assets/zichron-yehuda-crest.png')
  })

  it('normalizes legacy logoPath to /assets/crest.png', () => {
    vi.mocked(useKioskStore).mockReturnValue({
      ...defaultMockState,
      appConfig: {
        ...defaultMockState.appConfig,
        logoPath: '../shared/assets/crest.png',
      },
    } as any)

    render(<IdleView onAdminTrigger={mockAdminTrigger} />)
    const crestImg = screen.getByAltText('שמעתא - מערכת שיעורי תורה')
    expect(crestImg.getAttribute('src')).toBe('/assets/crest.png')
  })

  it('renders prompt text and studio branding', () => {
    render(<IdleView onAdminTrigger={mockAdminTrigger} />)

    const promptEl = document.getElementById('idle-prompt-display')
    expect(promptEl).not.toBeNull()
    expect(promptEl?.textContent).toBe('חבר כונן USB כדי להתחיל בהעתקת שיעורים')

    expect(screen.getByText('שמעתא - מאגר השיעורים')).toBeDefined()
    expect(screen.getByText('המערכת מוכנה לקליטת דיסק-און-קי')).toBeDefined()
  })

  it('renders USB CTA button when a drive is connected and switches to main view on click', () => {
    vi.mocked(useKioskStore).mockReturnValue({
      ...defaultMockState,
      connectedDrives: [{ driveLetter: 'E:', displayName: 'SanDisk', totalSizeBytes: 1000000 }],
      selectedDrive: { driveLetter: 'E:', displayName: 'SanDisk', totalSizeBytes: 1000000 },
    } as any)

    render(<IdleView onAdminTrigger={mockAdminTrigger} />)

    const ctaBtn = screen.getByText(/זוהה כונן USB/i)
    expect(ctaBtn).toBeDefined()

    fireEvent.click(ctaBtn)
    expect(mockSwitchView).toHaveBeenCalledWith('main')
  })

  it('renders rich HTML announcement when enabled with viewport id and card id', () => {
    vi.mocked(useKioskStore).mockReturnValue({
      ...defaultMockState,
      appConfig: {
        ...defaultMockState.appConfig,
        idleAnnouncementEnabled: true,
        idleAnnouncementTitle: 'הודעת שיעורים מיוחדת',
        idleAnnouncementContent: '<p>שיעור <b>מרתק</b> יתקיים הערב</p>',
        idleAnnouncementType: 'html',
      },
    } as any)

    render(<IdleView onAdminTrigger={mockAdminTrigger} />)

    const card = document.getElementById('idle-announcement-card')
    expect(card).not.toBeNull()

    const viewport = document.getElementById('idle-announcement-viewport')
    expect(viewport).not.toBeNull()

    expect(screen.getByText('הודעת שיעורים מיוחדת')).toBeDefined()
    expect(card?.querySelector('b')?.textContent).toBe('מרתק')
  })

  it('has #admin-secret-trigger attached to the DOM for test automation', () => {
    render(<IdleView onAdminTrigger={mockAdminTrigger} />)

    const secretTrigger = document.getElementById('admin-secret-trigger')
    expect(secretTrigger).not.toBeNull()

    fireEvent.click(secretTrigger!)
    expect(mockAdminTrigger).toHaveBeenCalled()
  })

  it('does not render dev button when isDevMode is false', () => {
    vi.mocked(useKioskStore).mockReturnValue({
      ...defaultMockState,
      isDevMode: false,
    } as any)

    render(<IdleView onAdminTrigger={mockAdminTrigger} />)
    expect(screen.queryByText(/הדמה חיבור USB/i)).toBeNull()
    expect(screen.queryByText(/מצב מפתח: כוננים פנימיים/i)).toBeNull()
  })

  it('renders dev button when isDevMode is true and toggles internal drives', () => {
    vi.mocked(useKioskStore).mockReturnValue({
      ...defaultMockState,
      isDevMode: true,
      internalDrivesActive: false,
    } as any)

    render(<IdleView onAdminTrigger={mockAdminTrigger} />)
    const devBtn = screen.getByText(/הדמה חיבור USB/i)
    expect(devBtn).toBeDefined()

    fireEvent.click(devBtn)
    expect(mockToggleDevDrives).toHaveBeenCalled()
  })
})
