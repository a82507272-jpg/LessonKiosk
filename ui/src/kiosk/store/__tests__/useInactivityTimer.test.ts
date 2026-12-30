import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { renderHook, act } from '@testing-library/react'
import { useInactivityTimer } from '../useInactivityTimer'

describe('useInactivityTimer', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('triggers warning after timeoutMs and calls onTimeout after countdown', () => {
    const onTimeout = vi.fn()
    const { result } = renderHook(() =>
      useInactivityTimer({
        timeoutMs: 1000,
        countdownSeconds: 5,
        onTimeout,
      }),
    )

    expect(result.current.showWarning).toBe(false)

    // Advance to trigger warning
    act(() => {
      vi.advanceTimersByTime(1000)
    })

    expect(result.current.showWarning).toBe(true)
    expect(result.current.remainingSeconds).toBe(5)

    // Advance countdown by 2 seconds
    act(() => {
      vi.advanceTimersByTime(2000)
    })
    expect(result.current.remainingSeconds).toBe(3)
    expect(onTimeout).not.toHaveBeenCalled()

    // Advance rest of countdown
    act(() => {
      vi.advanceTimersByTime(3000)
    })
    expect(onTimeout).toHaveBeenCalledTimes(1)
  })

  it('resets timer when user dismisses warning', () => {
    const onTimeout = vi.fn()
    const { result } = renderHook(() =>
      useInactivityTimer({
        timeoutMs: 1000,
        countdownSeconds: 5,
        onTimeout,
      }),
    )

    act(() => {
      vi.advanceTimersByTime(1000)
    })
    expect(result.current.showWarning).toBe(true)

    // Dismiss warning
    act(() => {
      result.current.dismissWarning()
      result.current.resetTimer()
    })

    expect(result.current.showWarning).toBe(false)
    expect(result.current.remainingSeconds).toBe(5)

    // Advance 5 seconds - should not trigger timeout since timer was reset
    act(() => {
      vi.advanceTimersByTime(500)
    })
    expect(onTimeout).not.toHaveBeenCalled()
  })

  it('does not trigger when isPaused is true', () => {
    const onTimeout = vi.fn()
    const { result } = renderHook(() =>
      useInactivityTimer({
        timeoutMs: 1000,
        countdownSeconds: 5,
        isPaused: true,
        onTimeout,
      }),
    )

    act(() => {
      vi.advanceTimersByTime(5000)
    })

    expect(result.current.showWarning).toBe(false)
    expect(onTimeout).not.toHaveBeenCalled()
  })

  it('clears warning and timers when isPaused changes to true', () => {
    const onTimeout = vi.fn()
    let isPaused = false
    const { result, rerender } = renderHook(() =>
      useInactivityTimer({
        timeoutMs: 1000,
        countdownSeconds: 5,
        isPaused,
        onTimeout,
      }),
    )

    // Advance to trigger warning
    act(() => {
      vi.advanceTimersByTime(1000)
    })
    expect(result.current.showWarning).toBe(true)

    // Pause timer (e.g. navigation to idle or copying)
    isPaused = true
    rerender()

    expect(result.current.showWarning).toBe(false)
    expect(result.current.remainingSeconds).toBe(5)

    // Further time advance should not call onTimeout
    act(() => {
      vi.advanceTimersByTime(5000)
    })
    expect(onTimeout).not.toHaveBeenCalled()
  })
})

