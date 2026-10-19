import * as React from 'react'
import { describe, it, expect, beforeEach } from 'vitest'
import { render, screen, fireEvent } from '@testing-library/react'
import { RequestsPane } from '../RequestsPane'
import { useAdminStore } from '@/admin/store/useAdminStore'

describe('RequestsPane Component', () => {
  beforeEach(() => {
    useAdminStore.setState({
      pendingRequests: [
        {
          id: 'req_1',
          studentName: 'שמעון כהן',
          lessonName: 'מסכת ברכות פרק ראשון',
          originalFileName: 'berachot.mp3',
          pendingFilePath: 'C:\\pending\\berachot.mp3',
          fileSizeBytes: 15000000,
          submittedAt: '2026-09-12T14:30:00Z',
          status: 'Pending',
          audioUrl: '',
          note: 'הוקלט בבית המדרש',
          requestedTargetFolderPath: 'עיון/ברכות',
        },
        {
          id: 'req_2',
          studentName: 'לוי לוין',
          lessonName: 'דיני מוקצה',
          originalFileName: 'mukze.mp3',
          pendingFilePath: 'C:\\pending\\mukze.mp3',
          fileSizeBytes: 20000000,
          submittedAt: '2026-09-13T10:00:00Z',
          status: 'Pending',
          audioUrl: '',
          note: 'חבורה קצרה',
          requestedTargetFolderPath: 'הלכה/שבת',
        },
      ],
      activeAudioRequest: null,
    })
  })

  it('renders requests and filters by search query', () => {
    render(<RequestsPane />)

    expect(screen.getByText('מסכת ברכות פרק ראשון')).toBeInTheDocument()
    expect(screen.getByText('דיני מוקצה')).toBeInTheDocument()

    // Filter by query
    const searchInput = screen.getByPlaceholderText(/חיפוש לפי שם תלמיד/)
    fireEvent.change(searchInput, { target: { value: 'ברכות' } })

    expect(screen.getByText('מסכת ברכות פרק ראשון')).toBeInTheDocument()
    expect(screen.queryByText('דיני מוקצה')).not.toBeInTheDocument()
  })

  it('triggers audio playback when clicking play button', () => {
    render(<RequestsPane />)

    const playButtons = screen.getAllByRole('button', { name: /השמע/ })
    expect(playButtons.length).toBeGreaterThan(0)

    fireEvent.click(playButtons[0])
    expect(useAdminStore.getState().activeAudioRequest?.id).toBe('req_1')
  })
})
