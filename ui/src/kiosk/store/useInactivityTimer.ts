import * as React from 'react'

export interface UseInactivityTimerOptions {
  timeoutMs?: number // Default: 100,000 ms (100s)
  countdownSeconds?: number // Default: 20 seconds
  isPaused?: boolean
  onTimeout?: () => void
}

export function useInactivityTimer({
  timeoutMs = 100_000,
  countdownSeconds = 20,
  isPaused = false,
  onTimeout,
}: UseInactivityTimerOptions = {}) {
  const [showWarning, setShowWarning] = React.useState<boolean>(false)
  const [remainingSeconds, setRemainingSeconds] = React.useState<number>(countdownSeconds)

  const timeoutTimerRef = React.useRef<ReturnType<typeof setTimeout> | null>(null)
  const countdownIntervalRef = React.useRef<ReturnType<typeof setInterval> | null>(null)
  const onTimeoutRef = React.useRef(onTimeout)
  onTimeoutRef.current = onTimeout

  const clearTimers = React.useCallback(() => {
    if (timeoutTimerRef.current) {
      clearTimeout(timeoutTimerRef.current)
      timeoutTimerRef.current = null
    }
    if (countdownIntervalRef.current) {
      clearInterval(countdownIntervalRef.current)
      countdownIntervalRef.current = null
    }
  }, [])

  const dismissWarning = React.useCallback(() => {
    setShowWarning(false)
    setRemainingSeconds(countdownSeconds)
    if (countdownIntervalRef.current) {
      clearInterval(countdownIntervalRef.current)
      countdownIntervalRef.current = null
    }
  }, [countdownSeconds])

  const startCountdown = React.useCallback(() => {
    if (isPaused) return

    setShowWarning(true)
    setRemainingSeconds(countdownSeconds)

    if (countdownIntervalRef.current) {
      clearInterval(countdownIntervalRef.current)
    }

    let remaining = countdownSeconds
    countdownIntervalRef.current = setInterval(() => {
      remaining -= 1
      setRemainingSeconds(remaining)

      if (remaining <= 0) {
        if (countdownIntervalRef.current) {
          clearInterval(countdownIntervalRef.current)
          countdownIntervalRef.current = null
        }
        setShowWarning(false)
        onTimeoutRef.current?.()
      }
    }, 1000)
  }, [countdownSeconds, isPaused])

  const resetTimer = React.useCallback(() => {
    dismissWarning()
    clearTimers()

    if (isPaused) return

    timeoutTimerRef.current = setTimeout(() => {
      startCountdown()
    }, timeoutMs)
  }, [clearTimers, dismissWarning, isPaused, startCountdown, timeoutMs])

  // Bind global activity listeners
  React.useEffect(() => {
    if (isPaused) {
      clearTimers()
      dismissWarning()
      return
    }

    const activityEvents = [
      'pointerdown',
      'keydown',
      'touchstart',
      'mousemove',
      'wheel',
      'click',
    ]

    let lastActivityTime = Date.now()
    const handleActivity = () => {
      const now = Date.now()
      // Throttle rapid mousemove events to at most once per 500ms
      if (now - lastActivityTime > 500) {
        lastActivityTime = now
        resetTimer()
      }
    }

    activityEvents.forEach((evt) => {
      window.addEventListener(evt, handleActivity, { passive: true })
    })

    resetTimer()

    return () => {
      activityEvents.forEach((evt) => {
        window.removeEventListener(evt, handleActivity)
      })
      clearTimers()
    }
  }, [clearTimers, dismissWarning, isPaused, resetTimer])

  return {
    showWarning,
    remainingSeconds,
    resetTimer,
    dismissWarning,
  }
}
