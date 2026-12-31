import * as React from 'react'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { AnnouncementRenderer } from '@/components/Announcement'
import { HardDrive, Wrench, ShieldAlert } from 'lucide-react'
import { PriEtzChaimLastUpdated } from '@/kiosk/components/PriEtzChaimLastUpdated'

export interface IdleViewProps {
  onAdminTrigger?: () => void
}

export function resolveLogoPath(path?: string): string {
  if (!path || !path.trim()) return '/assets/crest.png'
  const trimmed = path.trim()
  if (trimmed.includes('crest') || trimmed.includes('logo') || trimmed.startsWith('shared/')) {
    return '/assets/crest.png'
  }
  return trimmed
}

export const IdleView: React.FC<IdleViewProps> = ({ onAdminTrigger }) => {
  const {
    appConfig,
    priEtzChaimLastUpdatedUtc,
    isDevMode,
    internalDrivesActive,
    toggleDevDrives,
    connectedDrives,
    selectedDrive,
    switchView,
  } = useKioskStore()

  // Multi-tap detector for hidden admin entry (5 taps within 2.5 seconds)
  const crestTapRef = React.useRef<{ count: number; lastTime: number }>({ count: 0, lastTime: 0 })
  const handleCrestTap = React.useCallback(() => {
    const now = Date.now()
    if (now - crestTapRef.current.lastTime > 2500) {
      crestTapRef.current = { count: 1, lastTime: now }
    } else {
      crestTapRef.current.count += 1
      crestTapRef.current.lastTime = now
      if (crestTapRef.current.count >= 5) {
        crestTapRef.current = { count: 0, lastTime: 0 }
        onAdminTrigger?.()
      }
    }
  }, [onAdminTrigger])

  const studioName = appConfig?.studioName || "שמעתא - מאגר השיעורים"
  const idlePrompt = appConfig?.idlePromptText || 'חבר כונן USB כדי להתחיל בהעתקת שיעורים'

  // Announcement details
  const announcementEnabled = appConfig?.idleAnnouncementEnabled === true
  const announcementTitle = appConfig?.idleAnnouncementTitle || 'הודעת מערכת'
  const announcementContent = appConfig?.idleAnnouncementContent || ''
  const announcementType = appConfig?.idleAnnouncementType || 'none'

  return (
    <div
      id="view-idle"
      className="flex-1 flex flex-col justify-between items-center p-4 sm:p-8 bg-gradient-to-b from-slate-50 to-slate-100 select-none overflow-y-auto relative active"
    >
      {/* Hidden secret trigger areas in corners */}
      {onAdminTrigger && (
        <>
          <button
            type="button"
            id="admin-secret-trigger"
            onClick={onAdminTrigger}
            onDoubleClick={onAdminTrigger}
            className="opacity-0 absolute top-0 right-0 w-20 h-20 z-50 cursor-pointer"
            aria-label="כניסת מנהל נסתרת"
          />
          <button
            type="button"
            id="admin-secret-trigger-left"
            onClick={onAdminTrigger}
            onDoubleClick={onAdminTrigger}
            className="opacity-0 absolute top-0 left-0 w-20 h-20 z-50 cursor-pointer"
            aria-label="כניסת מנהל נסתרת שמאל"
          />
        </>
      )}

      {/* Top Bar with Time & Branding */}
      <header className="w-full flex justify-between items-center px-2 sm:px-4 shrink-0">
        <div className="flex items-center gap-2.5 sm:gap-3">
          <img
            src="/assets/crest.png"
            alt="שמעתא"
            onClick={handleCrestTap}
            className="w-8 h-8 sm:w-10 sm:h-10 object-contain drop-shadow-xs cursor-pointer"
            onError={(e) => {
              e.currentTarget.style.display = 'none'
            }}
          />
          <div>
            <h2 className="text-lg sm:text-xl font-extrabold tracking-tight text-slate-900 leading-none">
              {studioName}
            </h2>
            <p className="text-[11px] sm:text-xs text-slate-500 font-medium mt-1">
              עמדת שיעורים ממוחשבת
            </p>
          </div>
        </div>

        <PriEtzChaimLastUpdated
          lastUpdatedUtc={priEtzChaimLastUpdatedUtc}
          variant="pill"
        />
      </header>

      {/* Main Center Area: Triple Emblem Banner & Prompt */}
      <main className="flex flex-col items-center justify-center max-w-4xl w-full text-center space-y-4 sm:space-y-6 my-auto py-2">
        {/* Triple Emblem Row (Ateret Shlomo | Shma'ata | Zichron Yehuda) */}
        <div className="flex flex-wrap md:flex-nowrap items-center justify-center gap-3 sm:gap-6 md:gap-10 w-full max-w-4xl px-2 sm:px-4 py-1 sm:py-2">
          {/* Right (RTL): Yeshivat Ateret Shlomo */}
          <div className="order-2 md:order-1 flex-1 flex items-center justify-end max-w-[140px] sm:max-w-[180px] md:max-w-[210px]" title="ישיבת עטרת שלמה">
            <img
              src="/assets/ateret-shlomo-crest.png"
              alt="ישיבת עטרת שלמה"
              className="h-14 sm:h-20 md:h-28 max-w-full object-contain filter drop-shadow-md"
            />
          </div>

          {/* Center / Top on narrow screens: Main Shma'ata Emblem (5 taps triggers admin) */}
          <div
            className="order-1 md:order-2 w-full md:w-auto flex-shrink-0 flex items-center justify-center cursor-pointer mb-2 md:mb-0"
            title="שמעתא - מערכת שיעורי תורה"
            onClick={handleCrestTap}
          >
            <img
              src={resolveLogoPath(appConfig?.logoPath)}
              alt="שמעתא - מערכת שיעורי תורה"
              className="crest-large-img h-28 sm:h-44 md:h-56 max-w-[240px] sm:max-w-[360px] md:max-w-[420px] object-contain filter drop-shadow-xl"
            />
          </div>

          {/* Left (RTL): Zichron Yehuda Dedication Plaque */}
          <div
            className="order-3 flex-1 flex items-center justify-start max-w-[140px] sm:max-w-[180px] md:max-w-[210px]"
            title="זכרון יהודה"
          >
            <img
              src="/assets/zichron-yehuda-crest.png"
              alt="זכרון יהודה - לעילוי נשמת יהודה ב&quot;ר דוד שמואל ז&quot;ל"
              className="h-14 sm:h-20 md:h-28 max-w-full object-contain filter drop-shadow-md"
            />
          </div>
        </div>

        {/* Prompt Text */}
        <div className="space-y-1 sm:space-y-2">
          <h1 id="idle-prompt-display" className="text-xl sm:text-3xl font-extrabold text-slate-900 tracking-tight">
            {idlePrompt}
          </h1>
        </div>

        {/* USB CTA or Waiting Indicator */}
        {connectedDrives.length > 0 ? (
          <button
            type="button"
            onClick={() => switchView('main')}
            className="inline-flex items-center gap-2 sm:gap-2.5 px-4 sm:px-6 py-2.5 sm:py-3 rounded-2xl bg-primary text-white font-bold text-sm sm:text-base shadow-lg hover:bg-blue-700 active:scale-95 transition-all cursor-pointer animate-bounce"
          >
            <HardDrive className="w-4 h-4 sm:w-5 sm:h-5 shrink-0" />
            <span>זוהה כונן USB ({selectedDrive?.driveLetter || connectedDrives[0].driveLetter}) - לחץ כאן להתחלה</span>
          </button>
        ) : (
          <div className="inline-flex items-center gap-2 px-3 sm:px-4 py-1.5 sm:py-2 rounded-full bg-white border border-slate-200 shadow-xs text-xs font-semibold text-slate-600">
            <span className="w-2 h-2 rounded-full bg-emerald-500 animate-ping" />
            <span>המערכת מוכנה לקליטת דיסק-און-קי</span>
          </div>
        )}
      </main>

      {/* Announcement Card (if enabled) */}
      {announcementEnabled && announcementContent && announcementType !== 'none' && (
        <section
          id="idle-announcement-card"
          className="w-full max-w-2xl bg-white/95 border border-slate-200 shadow-md rounded-2xl p-4 mb-4 text-right"
        >
          {announcementTitle && (
            <div className="flex items-center gap-2 text-xs font-bold text-primary mb-1.5">
              <ShieldAlert className="w-4 h-4 shrink-0" />
              <span>{announcementTitle}</span>
            </div>
          )}
          <div
            id="idle-announcement-viewport"
            className="idle-announcement-viewport text-sm text-slate-700 leading-relaxed"
          >
            <AnnouncementRenderer
              type={announcementType}
              content={announcementContent}
              title={announcementTitle}
            />
          </div>
        </section>
      )}

      {/* Bottom Footer with Dev Toggle */}
      <footer className="w-full flex justify-between items-center text-xs text-slate-400 pt-2 border-t border-slate-200/60">
        <div>
          <span>שמעתא v1.2</span>
        </div>

        {isDevMode && (
          <div className="flex items-center gap-2">
            {/* Dev button for offline testing without USB */}
            <button
              type="button"
              onClick={toggleDevDrives}
              className={`px-2.5 py-1 rounded-lg text-xs font-medium border flex items-center gap-1.5 transition-colors ${
                internalDrivesActive
                  ? 'bg-amber-100 text-amber-800 border-amber-300'
                  : 'bg-white text-slate-500 border-slate-200 hover:bg-slate-100'
              }`}
            >
              <Wrench className="w-3.5 h-3.5" />
              <span>{internalDrivesActive ? 'מצב מפתח: כוננים פנימיים פעילים' : 'הדמה חיבור USB (Dev)'}</span>
            </button>
          </div>
        )}
      </footer>
    </div>
  )
}
