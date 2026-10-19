import * as React from 'react'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { formatFullHebrewDate } from '@/components/StatusBar/hebrewDate'
import { AnnouncementRenderer } from '@/components/Announcement'
import { HardDrive, Wrench, ShieldAlert } from 'lucide-react'

export interface IdleViewProps {
  onAdminTrigger?: () => void
}

export const IdleView: React.FC<IdleViewProps> = ({ onAdminTrigger }) => {
  const { appConfig, isDevMode, toggleDevDrives, connectedDrives, selectedDrive, switchView } =
    useKioskStore()

  // Live time
  const [time, setTime] = React.useState<string>(() =>
    new Date().toLocaleTimeString('he-IL', { hour: '2-digit', minute: '2-digit', second: '2-digit' }),
  )
  const [hebrewDate, setHebrewDate] = React.useState<string>(() => formatFullHebrewDate(new Date()).hebrewDate)

  React.useEffect(() => {
    const timer = setInterval(() => {
      const now = new Date()
      setTime(now.toLocaleTimeString('he-IL', { hour: '2-digit', minute: '2-digit', second: '2-digit' }))
      setHebrewDate(formatFullHebrewDate(now).hebrewDate)
    }, 1000)
    return () => clearInterval(timer)
  }, [])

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
      {/* Hidden discreet trigger for automated test suites */}
      {onAdminTrigger && (
        <button
          type="button"
          id="admin-secret-trigger"
          onClick={onAdminTrigger}
          className="opacity-0 pointer-events-none absolute top-0 right-0 w-1 h-1"
          aria-hidden="true"
          tabIndex={-1}
        />
      )}

      {/* Top Bar with Time & Branding */}
      <header className="w-full flex justify-between items-center px-2 sm:px-4 shrink-0">
        <div className="flex items-center gap-2.5 sm:gap-3">
          <img
            src="/assets/crest.png"
            alt="שמעתא"
            className="w-8 h-8 sm:w-10 sm:h-10 object-contain drop-shadow-xs"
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

        <div className="text-left font-sans">
          <div className="text-xl sm:text-2xl font-bold tracking-tight text-slate-800">
            {time}
          </div>
          <div className="text-[11px] sm:text-xs text-slate-500 font-medium mt-0.5">
            {hebrewDate}
          </div>
        </div>
      </header>

      {/* Main Center Area: Triple Emblem Banner & Prompt */}
      <main className="flex flex-col items-center justify-center max-w-4xl w-full text-center space-y-4 sm:space-y-6 my-auto py-2">
        {/* Triple Emblem Row (Ateret Shlomo | Shma'ata | Zichron Yehuda) */}
        <div className="flex items-center justify-center gap-2 sm:gap-8 md:gap-12 w-full max-w-4xl px-2 sm:px-4 py-1 sm:py-2">
          {/* Right (RTL): Yeshivat Ateret Shlomo */}
          <div className="flex-1 flex items-center justify-end max-w-[200px]" title="ישיבת עטרת שלמה">
            <img
              src="/assets/ateret-shlomo-crest.png"
              alt="ישיבת עטרת שלמה"
              className="h-16 sm:h-28 md:h-36 max-w-full object-contain filter drop-shadow-md"
            />
          </div>

          {/* Center: Main Shma'ata Emblem */}
          <div className="flex-shrink-0" title="שמעתא - מערכת שיעורי תורה">
            <img
              src={appConfig?.logoPath || '/assets/crest.png'}
              alt="שמעתא - מערכת שיעורי תורה"
              className="crest-large-img h-24 sm:h-44 md:h-52 max-w-[200px] sm:max-w-[360px] object-contain filter drop-shadow-xl"
            />
          </div>

          {/* Left (RTL): Zichron Yehuda Dedication Plaque */}
          <div
            className="flex-1 flex items-center justify-start max-w-[200px]"
            title="זכרון יהודה"
          >
            <img
              src="/assets/zichron-yehuda-crest.png"
              alt="זכרון יהודה - לעילוי נשמת יהודה ב&quot;ר דוד שמואל ז&quot;ל"
              className="h-16 sm:h-28 md:h-36 max-w-full object-contain filter drop-shadow-md"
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

        <div className="flex items-center gap-2">
          {/* Dev button for offline testing without USB */}
          <button
            type="button"
            onClick={toggleDevDrives}
            className={`px-2.5 py-1 rounded-lg text-xs font-medium border flex items-center gap-1.5 transition-colors ${
              isDevMode
                ? 'bg-amber-100 text-amber-800 border-amber-300'
                : 'bg-white text-slate-500 border-slate-200 hover:bg-slate-100'
            }`}
          >
            <Wrench className="w-3.5 h-3.5" />
            <span>{isDevMode ? 'מצב מפתח: כוננים פנימיים פעילים' : 'הדמה חיבור USB (Dev)'}</span>
          </button>
        </div>
      </footer>
    </div>
  )
}
