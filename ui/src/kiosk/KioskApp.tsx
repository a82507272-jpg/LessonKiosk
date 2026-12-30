import * as React from 'react'
import { bridge } from '@/bridge/WebBridgeClient'
import type { FolderNode } from '@/bridge/bridgeTypes'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { useInactivityTimer } from '@/kiosk/store/useInactivityTimer'
import {
  StatusBar,
  KeyboardProvider,
  OnScreenKeyboard,
  PinPadModal,
} from '@/components'
import { IdleView, MainView, CopyView, RequestView } from '@/kiosk/views'
import {
  CopyProgressModal,
  FloatingCopyWidget,
  InactivityWarningModal,
  CopyCompletionModal,
} from '@/kiosk/modals'

export function KioskApp() {
  const {
    init,
    currentView,
    switchView,
    selectedDrive,
    connectedDrives,
    isCopying,
    copyProgress,
    isCopyModalOpen,
    isCopyMinimized,
    minimizeProgress,
    restoreProgress,
    cancelCopy,
    lastCompletedJobSummary,
    clearCompletedJobSummary,
    unlockFolder,
    resetSession,
  } = useKioskStore()

  // Initialize store and bridge event listeners
  React.useEffect(() => {
    const cleanup = init()
    return cleanup
  }, [init])

  // Inactivity Timer (100s inactivity -> 20s warning -> reset session)
  const handleInactivityTimeout = React.useCallback(() => {
    resetSession()
    setPinModalMode(null)
    setPendingFolder(null)
    setPinError(null)
    if (connectedDrives.length > 0) {
      switchView('main')
    } else {
      switchView('idle')
    }
  }, [connectedDrives.length, resetSession, switchView])

  const {
    showWarning: showInactivityWarning,
    remainingSeconds: inactivityRemaining,
    resetTimer: resetInactivity,
    dismissWarning: dismissInactivity,
  } = useInactivityTimer({
    timeoutMs: 100_000,
    countdownSeconds: 20,
    isPaused: isCopying || currentView === 'idle',
    onTimeout: handleInactivityTimeout,
  })

  // PIN Modal state: Folder vs Admin vs Request
  const [pinModalMode, setPinModalMode] = React.useState<'folder' | 'admin' | 'request' | null>(null)
  const [pendingFolder, setPendingFolder] = React.useState<FolderNode | null>(null)
  const [pinError, setPinError] = React.useState<string | null>(null)

  const handleFolderPasswordRequired = async (folder: FolderNode): Promise<boolean> => {
    setPendingFolder(folder)
    setPinModalMode('folder')
    setPinError(null)
    return false
  }

  const handleAdminTrigger = React.useCallback(() => {
    setPendingFolder(null)
    setPinModalMode('admin')
    setPinError(null)
  }, [])

  const handleRequestTrigger = React.useCallback(() => {
    setPendingFolder(null)
    setPinModalMode('request')
    setPinError(null)
  }, [])

  // Listen to physical combo event from C# (Ctrl + Alt + Shift + X)
  React.useEffect(() => {
    bridge.on('adminSecretComboTriggered', handleAdminTrigger)
    return () => {
      bridge.off('adminSecretComboTriggered', handleAdminTrigger)
    }
  }, [handleAdminTrigger])

  // Direct Browser-level shortcut key listener
  React.useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      // 1. Emergency Exit: Ctrl + Alt + Shift + F12
      if (e.ctrlKey && e.altKey && e.shiftKey && (e.key === 'F12' || e.code === 'F12')) {
        e.preventDefault()
        bridge.send('openEmergencyExit').catch(() => {})
        return
      }

      // 2. Admin trigger: Ctrl + Alt + Shift + X or Ctrl + Shift + A
      const isLegacyCombo = e.ctrlKey && e.altKey && e.shiftKey && (e.key === 'x' || e.key === 'X' || e.code === 'KeyX')
      const isSimpleCombo = e.ctrlKey && e.shiftKey && !e.altKey && (e.key === 'a' || e.key === 'A' || e.code === 'KeyA')
      if (isLegacyCombo || isSimpleCombo) {
        e.preventDefault()
        handleAdminTrigger()
        return
      }

      // 3. Dev toggle internal drives: Ctrl + Shift + D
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
  }, [handleAdminTrigger])

  const handlePinSubmit = async (pin: string) => {
    if (pinModalMode === 'folder' && pendingFolder) {
      try {
        const res = await bridge.send('verifyFolderPassword', {
          folderPath: pendingFolder.relativePath,
          password: pin,
        })

        if (res && res.isValid) {
          unlockFolder(pendingFolder.relativePath, pin)
          setPinModalMode(null)
          setPendingFolder(null)
        } else {
          setPinError('קוד אחראי שגוי!')
        }
      } catch (err: unknown) {
        const msg = err instanceof Error ? err.message : 'שגיאה באימות קוד אחראי'
        setPinError(msg)
      }
    } else if (pinModalMode === 'request') {
      try {
        const res = await bridge.send('verifyContentPassword', { password: pin })
        if (res && res.isValid) {
          setPinModalMode(null)
          switchView('request')
        } else {
          setPinError('קוד אחראי שגוי! הגישה למסך בקשת שיעור מוגבלת למורשים.')
        }
      } catch (err: unknown) {
        const msg = err instanceof Error ? err.message : 'שגיאה באימות קוד אחראי'
        setPinError(msg)
      }
    } else if (pinModalMode === 'admin') {
      try {
        const res = await bridge.send('loginAdmin', { password: pin })
        if (res && res.success) {
          setPinModalMode(null)
          // Navigation to admin/index.html is performed directly by C# host
        } else {
          setPinError('סיסמת מנהל שגויה!')
        }
      } catch (err: unknown) {
        const msg = err instanceof Error ? err.message : 'שגיאה בכניסת מנהל'
        setPinError(msg)
      }
    }
  }

  return (
    <KeyboardProvider>
      <div className="flex h-screen w-screen flex-col bg-slate-50 text-slate-900 overflow-hidden font-sans select-none">
        {/* Main Dynamic View Switching */}
        <div className="flex-1 flex flex-col overflow-hidden relative">
          {currentView === 'idle' && (
            <IdleView onAdminTrigger={handleAdminTrigger} />
          )}

          {currentView === 'main' && (
            <MainView
              onRequestTrigger={handleRequestTrigger}
              onAdminTrigger={handleAdminTrigger}
            />
          )}

          {currentView === 'copy' && (
            <CopyView onFolderPasswordRequired={handleFolderPasswordRequired} />
          )}

          {currentView === 'request' && <RequestView />}
        </div>

        {/* Global Floating Copy Widget (when minimized) */}
        {isCopyMinimized && isCopying && (
          <FloatingCopyWidget
            progress={copyProgress}
            onRestore={restoreProgress}
            className={currentView === 'copy' ? 'bottom-[136px]' : 'bottom-14'}
          />
        )}

        {/* Copy Progress Modal */}
        <CopyProgressModal
          open={isCopyModalOpen && isCopying}
          progress={copyProgress}
          onMinimize={minimizeProgress}
          onCancel={cancelCopy}
        />

        {/* Copy Completion / Result Modal */}
        <CopyCompletionModal
          summary={lastCompletedJobSummary}
          onClose={() => {
            const wasUpload = lastCompletedJobSummary?.copyMode === 'upload'
            clearCompletedJobSummary()
            if (wasUpload) {
              switchView('main')
            }
          }}
        />

        {/* Inactivity Warning Modal */}
        <InactivityWarningModal
          open={showInactivityWarning && currentView !== 'idle'}
          remainingSeconds={inactivityRemaining}
          onContinue={() => {
            dismissInactivity()
            resetInactivity()
          }}
        />

        {/* Live Status Bar */}
        <StatusBar currentDrive={selectedDrive} />

        {/* Touch On-Screen Keyboard */}
        <OnScreenKeyboard />

        {/* PIN Pad Dialog (Folder Unlock / Admin Login / Request Auth) */}
        <PinPadModal
          open={pinModalMode !== null}
          title={
            pinModalMode === 'admin'
              ? '🔒 כניסת מנהל מערכת'
              : pinModalMode === 'request'
                ? '🔒 בקשת הוספת שיעור - אימות קוד אחראי'
                : '🔒 תיקייה מוגנת - קוד אחראי'
          }
          subtitle={
            pinModalMode === 'admin'
              ? 'הזן סיסמת מנהל לפתיחת לוח הבקרה'
              : pinModalMode === 'request'
                ? 'הזן קוד אחראי לפתיחת טופס הבקשה'
                : pendingFolder
                  ? `הזן קוד אחראי לצפייה בתיקייה '${pendingFolder.name}'`
                  : 'הזן קוד אחראי'
          }
          error={pinError}
          onSubmit={handlePinSubmit}
          onCancel={() => {
            setPinModalMode(null)
            setPendingFolder(null)
            setPinError(null)
          }}
        />
      </div>
    </KeyboardProvider>
  )
}
export default KioskApp
