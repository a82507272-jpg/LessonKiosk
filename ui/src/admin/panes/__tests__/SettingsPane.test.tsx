import * as React from 'react'
import { describe, it, expect, beforeEach } from 'vitest'
import { render, screen, fireEvent } from '@testing-library/react'
import { SettingsPane } from '../SettingsPane'
import { useAdminStore } from '@/admin/store/useAdminStore'

describe('SettingsPane Component', () => {
  beforeEach(() => {
    useAdminStore.setState({
      appConfig: {
        studioName: 'ישיבת בית יוסף',
        idlePromptText: 'חבר דיסק-און-קי לתחילת העתקה',
        copyButtonText: 'העתק',
        requestButtonText: 'בקש',
        primaryColor: '#2563EB',
        backgroundColor: '#0F172A',
        textColor: '#FFFFFF',
        logoPath: '',
        backgroundImagePath: '',
        enableAnimations: true,
        noiseReductionFolders: [],
        destinationFolderName: 'שיעורים',
        lessonsRootPath: 'C:\\Lessons',
        customTexts: {},
        blockProtectedFoldersAccess: false,
        protectedFoldersBlockedMessage: 'הודעת חסימה',
        idleAnnouncementEnabled: true,
        idleAnnouncementTitle: 'הודעת הנהלה',
        idleAnnouncementType: 'text',
        idleAnnouncementContent: 'נא לשמור על השקט',
        idleAnnouncementFileName: '',
        idleAnnouncementAutoScroll: true,
        idleAnnouncementScrollSpeed: 25,
      },
    })
  })

  it('renders settings fields and populates values from config', () => {
    render(<SettingsPane />)

    expect(screen.getByText('ספריית השיעורים הראשית')).toBeInTheDocument()
    expect(screen.getByDisplayValue('C:\\Lessons')).toBeInTheDocument()
    expect(screen.getByDisplayValue('ישיבת בית יוסף')).toBeInTheDocument()
    expect(screen.getByDisplayValue('חבר דיסק-און-קי לתחילת העתקה')).toBeInTheDocument()
    expect(screen.getByDisplayValue('הודעת הנהלה')).toBeInTheDocument()
    expect(screen.getAllByText('נא לשמור על השקט').length).toBeGreaterThan(0)
  })

  it('updates studio name on input', () => {
    render(<SettingsPane />)

    const studioInput = screen.getByDisplayValue('ישיבת בית יוסף')
    fireEvent.change(studioInput, { target: { value: 'ישיבת פוניבז׳' } })
    expect(studioInput).toHaveValue('ישיבת פוניבז׳')
  })
})
