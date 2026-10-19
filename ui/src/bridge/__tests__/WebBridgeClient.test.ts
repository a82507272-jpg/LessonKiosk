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
})
