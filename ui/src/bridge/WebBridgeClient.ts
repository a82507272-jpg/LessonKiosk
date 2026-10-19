import type {
  ActionName,
  CommandPayloads,
  CommandReturns,
  EventName,
  EventPayloads,
  WebBridgeEvent,
  WebBridgeRequest,
  WebBridgeResponse,
} from './bridgeTypes'

export class BridgeError extends Error {
  constructor(
    message: string,
    public readonly errorType: string | null = null,
  ) {
    super(message)
    this.name = 'BridgeError'
  }
}

type EventHandler<T> = (data: T) => void

const LONG_TIMEOUT_ACTIONS: ReadonlySet<ActionName> = new Set([
  'getFolderTree',
  'searchFolderTree',
  'getFolderFiles',
])

export class WebBridgeClient {
  private reqCounter = 0
  private readonly pending = new Map<
    string,
    {
      resolve: (data: any) => void
      reject: (err: Error) => void
      timer: ReturnType<typeof setTimeout>
    }
  >()
  private readonly listeners = new Map<string, Set<EventHandler<any>>>()
  private mockModule: typeof import('./browserMock') | null = null

  public readonly isWebView: boolean

  constructor() {
    this.isWebView = Boolean(window.chrome?.webview?.postMessage)

    if (this.isWebView) {
      window.chrome.webview.addEventListener('message', this.handleMessage)
    }
  }

  private handleMessage = (event: MessageEvent<any>) => {
    const raw = event.data
    const msg = typeof raw === 'string' ? (JSON.parse(raw) as any) : raw
    if (!msg) return

    // Response message: has id and success boolean
    if (msg.id && typeof msg.success === 'boolean') {
      const resp = msg as WebBridgeResponse
      const pendingReq = this.pending.get(resp.id)
      if (pendingReq) {
        clearTimeout(pendingReq.timer)
        this.pending.delete(resp.id)
        if (resp.success) {
          pendingReq.resolve(resp.data)
        } else {
          pendingReq.reject(new BridgeError(resp.error || 'Unknown bridge error', resp.errorType))
        }
      }
      return
    }

    // Push event: has event name
    if (msg.event) {
      const evt = msg as WebBridgeEvent
      const handlers = this.listeners.get(evt.event)
      handlers?.forEach((fn) => {
        try {
          fn(evt.data)
        } catch (err) {
          console.error(`Error in WebBridge event listener for "${evt.event}":`, err)
        }
      })
    }
  }

  public async send<A extends ActionName>(
    action: A,
    payload?: CommandPayloads[A],
  ): Promise<CommandReturns[A]> {
    if (!this.isWebView) {
      if (!this.mockModule) {
        this.mockModule = await import('./browserMock')
      }
      return this.mockModule.handleMockCommand(action, payload, this.dispatchMockEvent)
    }

    const id = `req_${++this.reqCounter}_${Date.now()}`
    const timeoutMs = LONG_TIMEOUT_ACTIONS.has(action) ? 60_000 : 30_000

    return new Promise<CommandReturns[A]>((resolve, reject) => {
      const timer = setTimeout(() => {
        this.pending.delete(id)
        reject(new BridgeError(`Command "${action}" timed out after ${timeoutMs}ms`, 'Timeout'))
      }, timeoutMs)

      this.pending.set(id, { resolve, reject, timer })

      const req: WebBridgeRequest = { id, action, payload }
      window.chrome.webview.postMessage(req)
    })
  }

  public on<E extends EventName>(event: E, handler: EventHandler<EventPayloads[E]>): () => void {
    if (!this.listeners.has(event)) {
      this.listeners.set(event, new Set())
    }
    this.listeners.get(event)!.add(handler)
    return () => this.off(event, handler)
  }

  public off<E extends EventName>(event: E, handler: EventHandler<EventPayloads[E]>): void {
    this.listeners.get(event)?.delete(handler)
  }

  private dispatchMockEvent = <E extends EventName>(event: E, data: EventPayloads[E]) => {
    const handlers = this.listeners.get(event)
    handlers?.forEach((fn) => fn(data))
  }

  public destroy(): void {
    if (this.isWebView) {
      window.chrome.webview.removeEventListener('message', this.handleMessage)
    }
    this.pending.forEach(({ timer, reject }) => {
      clearTimeout(timer)
      reject(new BridgeError('WebBridge destroyed', 'Aborted'))
    })
    this.pending.clear()
    this.listeners.clear()
  }
}

// Global singleton
export const bridge = new WebBridgeClient()
