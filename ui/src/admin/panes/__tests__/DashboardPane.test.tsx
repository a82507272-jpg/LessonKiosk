import * as React from 'react'
import { describe, it, expect, beforeEach } from 'vitest'
import { render, screen } from '@testing-library/react'
import { DashboardPane } from '../DashboardPane'
import { useAdminStore } from '@/admin/store/useAdminStore'

describe('DashboardPane Component', () => {
  beforeEach(() => {
    useAdminStore.setState({
      drives: [
        {
          driveLetter: 'E:\\',
          volumeLabel: 'USB_DISK',
          totalSizeBytes: 32000000000,
          totalFreeSpaceBytes: 15000000000,
          availableFreeSpaceBytes: 15000000000,
          driveFormat: 'FAT32',
          isReady: true,
          displayName: 'USB_DISK (E:)',
          formattedAvailableSpace: '14 GB',
          formattedTotalSize: '30 GB',
        },
      ],
      totalLessonsCount: 42,
      pendingRequests: [
        {
          id: 'req_1',
          studentName: 'ראובן ראובני',
          lessonName: 'הלכות פסח',
          originalFileName: 'pesach.mp3',
          pendingFilePath: 'C:\\pending\\pesach.mp3',
          fileSizeBytes: 8000000,
          submittedAt: '2026-09-10T10:00:00Z',
          status: 'Pending',
          audioUrl: '',
        },
      ],
      appConfig: {
        studioName: 'ישיבת פורת יוסף',
        idlePromptText: 'חבר כונן',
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
        lessonsRootPath: 'D:\\Lessons',
        customTexts: {},
        blockProtectedFoldersAccess: false,
        protectedFoldersBlockedMessage: '',
        idleAnnouncementEnabled: true,
        idleAnnouncementTitle: 'מודעת בדיקה',
        idleAnnouncementType: 'text',
        idleAnnouncementContent: 'שלום לכולם',
        idleAnnouncementFileName: '',
        idleAnnouncementAutoScroll: true,
        idleAnnouncementScrollSpeed: 30,
      },
      systemInfo: {
        machineName: 'KIOSK-01',
        osVersion: 'Win11',
        appVersion: '1.2.0',
      },
    })
  })

  it('renders KPI cards and studio title', () => {
    render(<DashboardPane />)

    expect(screen.getByText('שלום למנהל המערכת 👋')).toBeInTheDocument()
    expect(screen.getByText(/עמדת ישיבת פורת יוסף/)).toBeInTheDocument()
    expect(screen.getByText('42')).toBeInTheDocument()
    expect(screen.getByText(/14 ג"ב פנוי/)).toBeInTheDocument()
    expect(screen.getByText('הלכות פסח')).toBeInTheDocument()
    expect(screen.getByText('ראובן ראובני')).toBeInTheDocument()
  })
})
