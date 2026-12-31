import * as React from 'react'
import { bridge } from '@/bridge/WebBridgeClient'
import {
  LayoutDashboard,
  FolderTree,
  Inbox,
  FileText,
  Settings,
  ScrollText,
  Lock,
  Power,
  AlertTriangle,
} from 'lucide-react'
import {
  StatusBar,
  KeyboardProvider,
  OnScreenKeyboard,
} from '@/components'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import { useInactivityTimer } from '@/kiosk/store/useInactivityTimer'
import { useAdminStore, type AdminPane } from '@/admin/store/useAdminStore'
import {
  DashboardPane,
  FoldersPane,
  RequestsPane,
  PriEtzChaimImportPane,
  SettingsPane,
  LogsPane,
} from '@/admin/panes'
import { AudioPlayerDock } from '@/admin/components/AudioPlayerDock'
import { AdminConfirmDialog } from '@/admin/components/AdminConfirmDialog'

const NAV_ITEMS: Array<{
  pane: AdminPane
  label: string
  icon: React.ComponentType<{ className?: string }>
}> = [
  { pane: 'dashboard', label: 'לוח בקרה', icon: LayoutDashboard },
  { pane: 'folders', label: 'ניהול תיקיות', icon: FolderTree },
  { pane: 'requests', label: 'בקשות שיעורים', icon: Inbox },
  { pane: 'priEtzChaim', label: 'פרי עץ חיים', icon: FileText },
  { pane: 'settings', label: 'הגדרות מערכת', icon: Settings },
  { pane: 'logs', label: 'יומן פעילות', icon: ScrollText },
]

export function AdminApp() {
  const {
    init,
    activePane,
    setActivePane,
    adminRole,
    drives,
    pendingRequests,
    activeAudioRequest,
    closeAudio,
    approveRequest,
    rejectRequest,
    logoutAdmin,
    requestMaintenanceExit,
    systemInfo,
    appConfig,
    isImporting,
  } = useAdminStore()

  // Initialize store and push listeners
  React.useEffect(() => {
    const cleanup = init()
    return cleanup
  }, [init])

  // Direct Browser-level shortcut key listener for emergency exit and dev toggle
  React.useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      // 1. Emergency Exit: Ctrl + Alt + Shift + F12
      if (e.ctrlKey && e.altKey && e.shiftKey && (e.key === 'F12' || e.code === 'F12')) {
        e.preventDefault()
        bridge.send('openEmergencyExit').catch(() => {})
        return
      }

      // 2. Dev toggle internal drives: Ctrl + Shift + D
      if (e.ctrlKey && e.shiftKey && !e.altKey && (e.key === 'd' || e.key === 'D' || e.code === 'KeyD')) {
        e.preventDefault()
        bridge.send('devToggleInternalDrives').catch(() => {})
        return
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => {
      window.removeEventListener('keydown', handleKeyDown)
    }
  }, [])

  // Maintenance Exit Confirmation State
  const [confirmMaintenance, setConfirmMaintenance] = React.useState<boolean>(false)
  const [isExiting, setIsExiting] = React.useState<boolean>(false)

  // 5-minute Inactivity Timer (300,000 ms + 20s warning modal -> logoutAdmin)
  const handleInactivityTimeout = React.useCallback(() => {
    logoutAdmin()
  }, [logoutAdmin])

  const {
    showWarning: showInactivityWarning,
    remainingSeconds: inactivityRemaining,
    dismissWarning: dismissInactivity,
  } = useInactivityTimer({
    timeoutMs: 300_000, // 5 minutes
    countdownSeconds: 20,
    isPaused: isImporting,
    onTimeout: handleInactivityTimeout,
  })

  const handleMaintenanceExit = async () => {
    setIsExiting(true)
    try {
      await requestMaintenanceExit()
    } finally {
      setIsExiting(false)
      setConfirmMaintenance(false)
    }
  }

  // Render current pane
  const renderPane = () => {
    if (adminRole === 'priEtzChaim') {
      return <PriEtzChaimImportPane />
    }
    switch (activePane) {
      case 'dashboard':
        return <DashboardPane />
      case 'folders':
        return <FoldersPane />
      case 'requests':
        return <RequestsPane />
      case 'priEtzChaim':
        return <PriEtzChaimImportPane />
      case 'settings':
        return <SettingsPane />
      case 'logs':
        return <LogsPane />
      default:
        return <DashboardPane />
    }
  }

  if (adminRole === 'priEtzChaim') {
    return (
      <KeyboardProvider>
        <div className="flex h-screen w-screen flex-col overflow-hidden bg-background font-sans text-foreground select-none" dir="rtl">
          <header className="flex items-center justify-between border-b border-border bg-card px-4 py-3 shadow-xs shrink-0">
            <div className="flex items-center gap-3">
              <img src="/assets/crest.png" alt="שמעתא" className="h-8 w-8 object-contain" onError={(e) => { e.currentTarget.style.display = 'none' }} />
              <div>
                <h1 className="text-base font-extrabold text-foreground">פרי עץ חיים — ממשק ייבוא</h1>
                <p className="text-xs text-muted-foreground">החלפת תיקיית המסמכים מתוך כונן USB</p>
              </div>
            </div>
            <Button
              type="button"
              variant="outline"
              onClick={() => logoutAdmin()}
              className="gap-2 h-10 px-4 text-xs font-semibold"
            >
              <Lock className="h-4 w-4 text-primary" />
              <span>חזרה לקיוסק</span>
            </Button>
          </header>

          <main className="flex-1 overflow-y-auto bg-muted/10 p-4 sm:p-6">
            <PriEtzChaimImportPane />
          </main>

          <StatusBar currentDrive={drives[0]} className="z-30 shrink-0" />
          <OnScreenKeyboard />
        </div>
      </KeyboardProvider>
    )
  }

  return (
    <KeyboardProvider>
      <div className="flex h-screen w-screen flex-col overflow-hidden bg-background font-sans text-foreground select-none" dir="rtl">
        {/* Main Application Area (Sidebar + Content) */}
        <div className="flex flex-1 overflow-hidden">
          {/* Right Sidebar */}
          <aside className="flex w-16 md:w-64 flex-col border-l border-border bg-card shadow-sm z-20 shrink-0 transition-all">
            {/* Header / Logo */}
            <div className="flex items-center gap-3 border-b border-border p-3 md:p-5 justify-center md:justify-start">
              <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-slate-100 border border-slate-200 shadow-xs overflow-hidden p-1">
                <img
                  src="/assets/crest.png"
                  alt="שמעתא"
                  className="h-8 w-8 object-contain"
                  onError={(e) => {
                    e.currentTarget.style.display = 'none'
                  }}
                />
              </div>
              <div className="min-w-0 hidden md:block">
                <h1 className="text-base font-extrabold tracking-tight text-foreground truncate">
                  {appConfig?.studioName || 'שמעתא'}
                </h1>
                <p className="text-xs text-muted-foreground">ממשק ניהול מערכת</p>
              </div>
            </div>

            {/* Navigation Links */}
            <nav className="flex-1 space-y-1 p-2 md:p-3 overflow-y-auto">
              {NAV_ITEMS.map((item) => {
                const Icon = item.icon
                const isActive = activePane === item.pane
                const isRequests = item.pane === 'requests'
                const reqCount = pendingRequests.length

                return (
                  <button
                    key={item.pane}
                    type="button"
                    onClick={() => setActivePane(item.pane)}
                    className={`flex w-full items-center justify-center md:justify-between rounded-lg p-2.5 md:px-3.5 md:py-3 text-sm font-semibold transition-all touch-manipulation ${
                      isActive
                        ? 'bg-primary text-primary-foreground shadow-sm'
                        : 'text-muted-foreground hover:bg-muted hover:text-foreground'
                    }`}
                    title={item.label}
                  >
                    <div className="flex items-center gap-3">
                      <Icon className={`h-5 w-5 shrink-0 ${isActive ? 'text-primary-foreground' : 'text-muted-foreground'}`} />
                      <span className="hidden md:inline">{item.label}</span>
                    </div>

                    {isRequests && reqCount > 0 && (
                      <Badge
                        variant={isActive ? 'secondary' : 'destructive'}
                        className={`hidden md:inline-flex px-2 py-0.5 text-xs font-bold ${!isActive ? 'animate-pulse' : ''}`}
                      >
                        {reqCount}
                      </Badge>
                    )}
                  </button>
                )
              })}
            </nav>

            {/* Bottom Actions: Return to Kiosk & Maintenance Exit */}
            <div className="border-t border-border p-2 md:p-3 space-y-2 bg-muted/20">
              {/* Logout to Kiosk */}
              <Button
                type="button"
                variant="outline"
                onClick={() => logoutAdmin()}
                className="flex w-full items-center justify-center md:justify-start gap-2.5 h-10 md:h-11 p-2 md:px-3 text-xs font-semibold text-foreground hover:border-primary/40 touch-manipulation"
                title="חזרה לנעילת קיוסק"
              >
                <Lock className="h-4 w-4 shrink-0 text-primary" />
                <span className="hidden md:inline">חזרה לנעילת קיוסק</span>
              </Button>

              {/* Maintenance Exit */}
              <Button
                type="button"
                variant="ghost"
                onClick={() => setConfirmMaintenance(true)}
                className="flex w-full items-center justify-center md:justify-start gap-2.5 h-9 md:h-10 p-2 md:px-3 text-xs text-muted-foreground hover:bg-destructive/10 hover:text-destructive touch-manipulation"
                title="יציאה לתחזוקת Windows"
              >
                <Power className="h-4 w-4 shrink-0" />
                <span className="hidden md:inline">יציאה לתחזוקת Windows</span>
              </Button>

              {/* System Info Footnote */}
              <div className="hidden md:block pt-1 text-center text-[10px] text-muted-foreground font-mono">
                {systemInfo?.machineName && <span>{systemInfo.machineName} • </span>}
                <span>גרסה {systemInfo?.appVersion || '1.2.0'}</span>
              </div>
            </div>
          </aside>

          {/* Center Content Workspace */}
          <main className="relative flex flex-1 flex-col overflow-y-auto bg-muted/10 p-3 sm:p-6 pb-28">
            {renderPane()}
          </main>
        </div>

        {/* Global Docked Audio Player (Active across all tabs) */}
        {activeAudioRequest && (
          <AudioPlayerDock
            request={activeAudioRequest}
            onClose={closeAudio}
            onApprove={(req) => approveRequest(req.id, req.requestedTargetFolderPath || undefined)}
            onReject={(req) => rejectRequest(req.id)}
          />
        )}

        {/* Bottom Status Bar */}
        <StatusBar
          currentDrive={drives[0]}
          className="z-30 shrink-0"
        />

        {/* On-Screen Touch Keyboard */}
        <OnScreenKeyboard />

        {/* Maintenance Exit Confirmation Modal */}
        <AdminConfirmDialog
          isOpen={confirmMaintenance}
          title="יציאה למצב תחזוקה של Windows"
          description={
            'אזהרה: פעולה זו תסגור את מעטפת הנעילה (Lockdown) של שמעתא ותפתח את שולחן העבודה של Windows לצורך עדכונים, הגדרות רשת ותחזוקת חומרה.\n\nהאם להמשיך ולסגור את העמדה?'
          }
          confirmText="צא לתחזוקה"
          cancelText="ביטול וחזרה"
          isDestructive={true}
          isLoading={isExiting}
          onConfirm={handleMaintenanceExit}
          onCancel={() => setConfirmMaintenance(false)}
        />

        {/* Inactivity Warning Modal (5-Minute Timeout) */}
        {showInactivityWarning && (
          <div
            className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 backdrop-blur-sm p-4"
            dir="rtl"
            onClick={dismissInactivity}
          >
            <div
              className="max-w-md w-full rounded-2xl border-2 border-amber-500 bg-card p-6 text-center shadow-2xl animate-in fade-in zoom-in-95 duration-200"
              onClick={(e) => e.stopPropagation()}
            >
              <div className="mx-auto mb-4 flex h-14 w-14 items-center justify-center rounded-full bg-amber-500/10 text-amber-500">
                <AlertTriangle className="h-8 w-8 animate-bounce" />
              </div>
              <h3 className="text-xl font-bold text-foreground">התרעת אי-פעילות מנהל</h3>
              <p className="mt-2 text-sm text-muted-foreground leading-relaxed">
                לא זוהתה פעילות במסך הניהול במשך 5 דקות.
                <br />
                העמדה תינעל ותחזור למסך הקיוסק בעוד:
              </p>
              <div className="my-5 text-4xl font-extrabold font-mono text-amber-500">
                {inactivityRemaining} שניות
              </div>
              <Button
                type="button"
                variant="default"
                onClick={dismissInactivity}
                className="w-full h-12 text-base font-bold bg-primary text-primary-foreground hover:bg-primary/90"
              >
                המשך עבודה בניהול
              </Button>
            </div>
          </div>
        )}
      </div>
    </KeyboardProvider>
  )
}
