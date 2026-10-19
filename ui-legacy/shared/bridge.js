/**
 * WebBridge Client עבור תקשורת JS ↔ C# ב-WebView2
 */
class WebBridgeClient {
    constructor() {
        this.pendingRequests = new Map();
        this.eventListeners = new Map();
        this.requestIdCounter = 0;
        this.mockHandler = null;
        this.isWebViewAvailable = typeof window.chrome !== 'undefined' && typeof window.chrome.webview !== 'undefined';

        if (this.isWebViewAvailable) {
            window.chrome.webview.addEventListener('message', (event) => {
                this.handleIncomingMessage(event.data);
            });
        } else {
            console.warn('[WebBridge] WebView2 אינו זמין בסביבה זו.');
        }
    }

    /**
     * שולח פקודה ל-C# וממתין לתשובה (Promise).
     * @param {string} action שם הפעולה (Action)
     * @param {object} payload פרמטרים
     * @returns {Promise<any>}
     */
    async send(action, payload = {}) {
        const id = `req_${++this.requestIdCounter}_${Date.now()}`;

        if (!this.isWebViewAvailable) {
            const handler = this.mockHandler || window.__webBridgeMockHandler;
            if (typeof handler === 'function') {
                return handler(action, payload);
            }
            console.error(`[WebBridge] WebView2 אינו זמין ואין Mock Handler רשום עבור הפעולה '${action}'.`);
            return Promise.reject(new Error(`WebView2 אינו זמין עבור הפעולה '${action}'`));
        }

        return new Promise((resolve, reject) => {
            this.pendingRequests.set(id, { resolve, reject, action });

            const message = { id, action, payload };
            window.chrome.webview.postMessage(message);

            // פסק זמן: 60 שניות לפעולות סריקת עץ/חיפוש במאגרים גדולים, ו-30 שניות לבקשות רגילות
            const timeoutMs = (action === 'getFolderTree' || action === 'searchFolderTree' || action === 'getFolderFiles') ? 60000 : 30000;
            setTimeout(() => {
                if (this.pendingRequests.has(id)) {
                    this.pendingRequests.delete(id);
                    reject(new Error(`פסק זמן עבור הפעולה '${action}'`));
                }
            }, timeoutMs);
        });
    }

    /**
     * הרשמה לאירועים יזומים מ-C#.
     * @param {string} eventName 
     * @param {Function} callback 
     */
    on(eventName, callback) {
        if (!this.eventListeners.has(eventName)) {
            this.eventListeners.set(eventName, []);
        }
        this.eventListeners.get(eventName).push(callback);
    }

    handleIncomingMessage(data) {
        try {
            const msg = typeof data === 'string' ? JSON.parse(data) : data;

            // 1. טיפול במענה לבקשה (Response)
            if (msg.id && this.pendingRequests.has(msg.id)) {
                const { resolve, reject } = this.pendingRequests.get(msg.id);
                this.pendingRequests.delete(msg.id);

                if (msg.success) {
                    resolve(msg.data);
                } else {
                    const err = new Error(msg.error || 'שגיאה בביצוע הפעולה בשרת');
                    err.errorType = msg.errorType;
                    reject(err);
                }
                return;
            }

            // 2. טיפול באירוע יזום (Event push)
            if (msg.event && this.eventListeners.has(msg.event)) {
                for (const handler of this.eventListeners.get(msg.event)) {
                    try {
                        handler(msg.data);
                    } catch (err) {
                        console.error(`[WebBridge] שגיאה ב-Handler של האירוע '${msg.event}':`, err);
                    }
                }
            }
        } catch (err) {
            console.error('[WebBridge] שגיאה בפענוח הודעה נכנסת:', err);
        }
    }

    /**
     * מגדיר Handler חיצוני של Mock (למשל לצורכי פיתוח בדפדפן עצמאי).
     * @param {Function} handler 
     */
    setMockHandler(handler) {
        this.mockHandler = handler;
    }
}

window.bridge = new WebBridgeClient();
