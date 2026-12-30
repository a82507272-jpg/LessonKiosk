import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { BridgeError, WebBridgeClient } from '../WebBridgeClient'

describe('WebBridgeClient', () => {
  let originalChrome: any

  beforeEach(() => {
    originalChrome = (window as any).chrome
  })

  afterEach(() => {
    ;(window as any).chrome = originalChrome
    vi.restoreAllMocks()
  })

  it('delegates to mock when window.chrome.webview is undefined', async () => {
    delete (window as any).chrome
    const client = new WebBridgeClient()
    expect(client.isWebView).toBe(false)

    const drives = await client.send('getConnectedDrives')
    expect(Array.isArray(drives)).toBe(true)
    expect(drives.length).toBeGreaterThan(0)
    expect(drives[0].driveLetter).toBe('E:\\')

    client.destroy()
  })

  it('sends postMessage and resolves when response message received', async () => {
    const postMessage = vi.fn()
    const listeners: Array<(e: any) => void> = []

    ;(window as any).chrome = {
      webview: {
        postMessage,
        addEventListener: (_type: string, fn: (e: any) => void) => {
          listeners.push(fn)
        },
        removeEventListener: vi.fn(),
      },
    }

    const client = new WebBridgeClient()
    expect(client.isWebView).toBe(true)

    // Send command
    const promise = client.send('getConnectedDrives')
    expect(postMessage).toHaveBeenCalledTimes(1)
    const sentReq = postMessage.mock.calls[0][0]
    expect(sentReq.action).toBe('getConnectedDrives')
    expect(sentReq.id).toBeDefined()

    // Simulate backend response
    listeners.forEach((fn) =>
      fn({
        data: {
          id: sentReq.id,
          action: 'getConnectedDrives',
          success: true,
          data: [{ driveLetter: 'F:\\', volumeLabel: 'TestDrive' }],
          error: null,
          errorType: null,
        },
      }),
    )

    const result = await promise
    expect(result).toEqual([{ driveLetter: 'F:\\', volumeLabel: 'TestDrive' }])

    client.destroy()
  })

  it('rejects with BridgeError when backend returns success: false', async () => {
    const postMessage = vi.fn()
    const listeners: Array<(e: any) => void> = []

    ;(window as any).chrome = {
      webview: {
        postMessage,
        addEventListener: (_type: string, fn: (e: any) => void) => {
          listeners.push(fn)
        },
        removeEventListener: vi.fn(),
      },
    }

    const client = new WebBridgeClient()
    const promise = client.send('loginAdmin', { password: 'wrong' })
    const sentReq = postMessage.mock.calls[0][0]

    listeners.forEach((fn) =>
      fn({
        data: {
          id: sentReq.id,
          action: 'loginAdmin',
          success: false,
          data: null,
          error: 'סיסמה שגויה',
          errorType: 'AdminAccessDenied',
        },
      }),
    )

    await expect(promise).rejects.toThrow('סיסמה שגויה')
    await expect(promise).rejects.toBeInstanceOf(BridgeError)

    client.destroy()
  })

  it('dispatches push events to listeners registered with on()', () => {
    const listeners: Array<(e: any) => void> = []

    ;(window as any).chrome = {
      webview: {
        postMessage: vi.fn(),
        addEventListener: (_type: string, fn: (e: any) => void) => {
          listeners.push(fn)
        },
        removeEventListener: vi.fn(),
      },
    }

    const client = new WebBridgeClient()
    const onUsbConnected = vi.fn()
    const unsub = client.on('usbConnected', onUsbConnected)

    // Simulate push event
    listeners.forEach((fn) =>
      fn({
        data: {
          event: 'usbConnected',
          data: { driveLetter: 'E:\\', volumeLabel: 'Kingston' },
        },
      }),
    )

    expect(onUsbConnected).toHaveBeenCalledWith({ driveLetter: 'E:\\', volumeLabel: 'Kingston' })

    // Unsubscribe
    unsub()
    listeners.forEach((fn) =>
      fn({
        data: {
          event: 'usbConnected',
          data: { driveLetter: 'G:\\', volumeLabel: 'SanDisk' },
        },
      }),
    )

    expect(onUsbConnected).toHaveBeenCalledTimes(1)
    client.destroy()
  })

  it('safely ignores non-JSON string messages without throwing SyntaxError', () => {
    const listeners: Array<(e: any) => void> = []

    ;(window as any).chrome = {
      webview: {
        postMessage: vi.fn(),
        addEventListener: (_type: string, fn: (e: any) => void) => {
          listeners.push(fn)
        },
        removeEventListener: vi.fn(),
      },
    }

    const client = new WebBridgeClient()
    expect(() => {
      listeners.forEach((fn) => fn({ data: 'invalid-json-{not:closed' }))
    }).not.toThrow()

    client.destroy()
  })

  it('rejects mock usage in production when chrome.webview is missing', async () => {
    delete (window as any).chrome
    const originalProd = import.meta.env.PROD
    ;(import.meta.env as any).PROD = true

    try {
      const client = new WebBridgeClient()
      await expect(client.send('getSystemInfo')).rejects.toThrow(
        'WebView2 host is not available',
      )
    } finally {
      ;(import.meta.env as any).PROD = originalProd
    }
  })

  it('handles synchronous postMessage errors and cleans up pending request and timer', async () => {
    ;(window as any).chrome = {
      webview: {
        postMessage: vi.fn(() => {
          throw new Error('IPC disconnected')
        }),
        addEventListener: vi.fn(),
        removeEventListener: vi.fn(),
      },
    }

    const client = new WebBridgeClient()
    await expect(client.send('getConnectedDrives')).rejects.toThrow(BridgeError)
    await expect(client.send('getConnectedDrives')).rejects.toThrow('IPC disconnected')

    client.destroy()
  })

  it('assigns 180s timeout to pickFolder and pickAnnouncementFile without timing out at 30s', async () => {
    vi.useFakeTimers()
    try {
      const postMessage = vi.fn()
      ;(window as any).chrome = {
        webview: {
          postMessage,
          addEventListener: vi.fn(),
          removeEventListener: vi.fn(),
        },
      }

      const client = new WebBridgeClient()
      const folderPromise = client.send('pickFolder')
      const announcementPromise = client.send('pickAnnouncementFile')

      // Fast forward 35 seconds (past the normal 30s timeout)
      vi.advanceTimersByTime(35_000)

      // Promises should still be pending (not rejected with timeout)
      let rejected = false
      folderPromise.catch(() => {
        rejected = true
      })
      announcementPromise.catch(() => {
        rejected = true
      })

      // Allow microtasks to execute
      await Promise.resolve()
      expect(rejected).toBe(false)

      client.destroy()
    } finally {
      vi.useRealTimers()
    }
  })
})

