import * as React from 'react'
import { HardDrive, Laptop, Clock, Calendar, CheckCircle2, AlertCircle } from 'lucide-react'
import { formatFullHebrewDate } from './hebrewDate'
import { formatHebrewSize } from '@/lib/utils'
import { bridge, WebBridgeClient } from '@/bridge/WebBridgeClient'
import type { UsbDriveInfo, SystemInfo } from '@/bridge/bridgeTypes'

export interface StatusBarProps {
  currentDrive?: UsbDriveInfo | null
  bridgeClient?: WebBridgeClient
  className?: string
}

function formatBytes(bytes?: number): string {
  if (!bytes || bytes <= 0) return '0 ג"ב'
  const gb = bytes / (1024 * 1024 * 1024)
  if (gb >= 1) {
    return `${gb.toFixed(1)} ג"ב`
  }
  return formatHebrewSize(bytes, 1)
}

export function StatusBar({ currentDrive, bridgeClient, className = '' }: StatusBarProps) {
  const [timeStr, setTimeStr] = React.useState<string>('')
  const [dateInfo, setDateInfo] = React.useState({ hebrewDate: '', gregorianFormatted: '' })
  const [systemInfo, setSystemInfo] = React.useState<SystemInfo | null>(null)
  const [drive, setDrive] = React.useState<UsbDriveInfo | null>(currentDrive || null)

  // Sync external drive prop
  React.useEffect(() => {
    if (currentDrive !== undefined) {
      setDrive(currentDrive)
    }
  }, [currentDrive])

  // Live Clock & Hebrew Date Timer
  React.useEffect(() => {
    const updateTimeAndDate = () => {
      const now = new Date()
      const hours = String(now.getHours()).padStart(2, '0')
      const minutes = String(now.getMinutes()).padStart(2, '0')
      setTimeStr(`${hours}:${minutes}`)
      setDateInfo(formatFullHebrewDate(now))
    }

    updateTimeAndDate()
    const timer = setInterval(updateTimeAndDate, 1000)
    return () => clearInterval(timer)
  }, [])

  // System info & Bridge USB drive events
  React.useEffect(() => {
    const activeBridge = bridgeClient || bridge

    activeBridge
      .send('getSystemInfo')
      .then((info) => setSystemInfo(info))
      .catch((err) => console.warn('Could not fetch system info:', err))

    const handleDriveConnected = (d: UsbDriveInfo) => setDrive(d)
    const handleDriveDisconnected = (data?: { driveLetter?: string }) => {
      const discLetter = (data?.driveLetter || '').toLowerCase()
      setDrive((prev) => {
        if (!prev || !discLetter || prev.driveLetter.toLowerCase() === discLetter) {
          return currentDrive && currentDrive.driveLetter.toLowerCase() !== discLetter
            ? currentDrive
            : null
        }
        return prev
      })
    }

    activeBridge.on('usbConnected', handleDriveConnected)
    activeBridge.on('usbDisconnected', handleDriveDisconnected)

    return () => {
      activeBridge.off('usbConnected', handleDriveConnected)
      activeBridge.off('usbDisconnected', handleDriveDisconnected)
    }
  }, [bridgeClient])

  const freeSpaceFormatted = drive ? formatBytes(drive.availableFreeSpaceBytes) : ''
  const totalSpaceFormatted = drive ? formatBytes(drive.totalSizeBytes) : ''

  return (
    <footer
      className={`h-11 w-full bg-white/95 backdrop-blur border-t border-slate-200 px-3 sm:px-4 flex items-center justify-between gap-2 text-xs text-slate-600 select-none z-40 shadow-sm overflow-hidden shrink-0 whitespace-nowrap ${className}`}
      data-testid="status-bar"
    >
      {/* Right side (RTL): Clock & Date */}
      <div className="flex items-center gap-2.5 sm:gap-4 shrink-0">
        {/* Live Clock */}
        <div
          className="flex items-center gap-1 font-bold text-slate-900 tracking-wider text-xs sm:text-sm"
          data-testid="status-clock"
        >
          <Clock className="w-3.5 h-3.5 sm:w-4 sm:h-4 text-primary shrink-0" />
          <span>{timeStr || '--:--'}</span>
        </div>

        {/* Hebrew Date */}
        <div
          className="flex items-center gap-1 cursor-help text-slate-600 hover:text-slate-900 transition-colors"
          title={`תאריך לועזי: ${dateInfo.gregorianFormatted}`}
          data-testid="status-hebrew-date"
        >
          <Calendar className="w-3.5 h-3.5 text-slate-500 shrink-0" />
          <span className="font-semibold truncate max-w-[110px] sm:max-w-none">
            {dateInfo.hebrewDate || '...'}
          </span>
        </div>
      </div>

      {/* Center: USB Drive Status */}
      <div className="flex items-center gap-1.5 sm:gap-2 shrink min-w-0 overflow-hidden" data-testid="status-usb-section">
        {drive ? (
          <div className="flex items-center gap-1.5 sm:gap-2 bg-slate-50 border border-slate-200 rounded-lg px-2 sm:px-2.5 py-0.5 sm:py-1 text-slate-800 shadow-xs min-w-0 max-w-full">
            <CheckCircle2 className="w-3.5 h-3.5 text-emerald-600 shrink-0" />
            <HardDrive className="w-3.5 h-3.5 text-primary shrink-0" />
            <span
              className="font-semibold text-slate-900 truncate max-w-[80px] sm:max-w-[170px]"
              title={`${drive.driveLetter} [${drive.displayName || drive.volumeLabel || 'דיסק-און-קי'}]`}
            >
              {drive.driveLetter} [{drive.displayName || drive.volumeLabel || 'דיסק-און-קי'}]
            </span>
            <span className="text-slate-500 text-[11px] truncate shrink-0">
              <span className="hidden sm:inline">({freeSpaceFormatted} פנוי מתוך {totalSpaceFormatted})</span>
              <span className="sm:hidden">({freeSpaceFormatted} פנוי)</span>
            </span>
          </div>
        ) : (
          <div className="flex items-center gap-1 text-slate-500 truncate">
            <AlertCircle className="w-3.5 h-3.5 text-amber-500 shrink-0" />
            <span className="truncate max-w-[120px] sm:max-w-none">לא זוהה כונן USB חיצוני</span>
          </div>
        )}
      </div>

      {/* Left side: Machine name & App Version */}
      <div className="hidden sm:flex items-center gap-2 sm:gap-3 text-slate-500 shrink-0" data-testid="status-system-info">
        {systemInfo && (
          <>
            <div className="hidden md:flex items-center gap-1">
              <Laptop className="w-3.5 h-3.5" />
              <span>{systemInfo.machineName}</span>
            </div>
            <span className="hidden md:inline text-slate-300">|</span>
            <span>גרסה {systemInfo.appVersion}</span>
          </>
        )}
      </div>
    </footer>
  )
}
