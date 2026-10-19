/**
 * ==========================================================================
 * SHMA'ATA KIOSK - DIALOG & TOAST SYSTEM
 * Reusable Luxury Modal Dialogs & Toast Notifications
 * ==========================================================================
 */

(function () {
    'use strict';

    function escapeHtml(str) {
        if (str === null || str === undefined) return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#039;');
    }

    const ICONS = {
        success: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><path d="M20 6L9 17l-5-5"/></svg>`,
        error: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="10"/><line x1="15" y1="9" x2="9" y2="15"/><line x1="9" y1="9" x2="15" y2="15"/></svg>`,
        warning: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><path d="M10.29 3.86L1.82 18a2 2 0 001.71 3h16.94a2 2 0 001.71-3L13.71 3.86a2 2 0 00-3.42 0z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/></svg>`,
        info: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="10"/><line x1="12" y1="16" x2="12" y2="12"/><line x1="12" y1="8" x2="12.01" y2="8"/></svg>`,
        question: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="10"/><path d="M9.09 9a3 3 0 015.83 1c0 2-3 3-3 3"/><line x1="12" y1="17" x2="12.01" y2="17"/></svg>`
    };

    function detectType(text) {
        if (!text) return 'info';
        const lower = String(text).toLowerCase();
        if (lower.includes('שגיא') || lower.includes('נכשל') || lower.includes('שגוי') || lower.includes('נדחתה') || lower.includes('חסום')) {
            return 'error';
        }
        if (lower.includes('בהצלחה') || lower.includes('אושר') || lower.includes('הושלמה בהצלחה')) {
            return 'success';
        }
        if (lower.includes('אזהרה') || lower.includes('בטוח') || lower.includes('שים לב') || lower.includes('זהירות')) {
            return 'warning';
        }
        return 'info';
    }

    function getDefaultTitle(type) {
        switch (type) {
            case 'success': return 'הצלחה';
            case 'error': return 'שגיאה';
            case 'warning': return 'אזהרה';
            case 'question': return 'אישור פעולה';
            case 'info':
            default: return 'הודעה';
        }
    }

    let toastContainer = null;
    function getToastContainer() {
        if (!toastContainer || !document.body.contains(toastContainer)) {
            toastContainer = document.createElement('div');
            toastContainer.className = 'app-toast-container';
            document.body.appendChild(toastContainer);
        }
        return toastContainer;
    }

    const AppDialog = {
        /**
         * Show an alert dialog.
         * @param {string|Object} options
         * @param {string} [options.title]
         * @param {string} options.message
         * @param {'info'|'success'|'error'|'warning'} [options.type]
         * @param {string} [options.confirmText="הבנתי"]
         * @returns {Promise<void>}
         */
        alert(options) {
            let opts = {};
            if (typeof options === 'string') {
                opts.message = options;
            } else if (options && typeof options === 'object') {
                opts = Object.assign({}, options);
            }

            const message = opts.message || '';
            const type = opts.type || detectType(message + ' ' + (opts.title || ''));
            const title = opts.title || getDefaultTitle(type);
            const confirmText = opts.confirmText || 'אישור';


            return new Promise((resolve) => {
                const overlay = document.createElement('div');
                overlay.className = `app-dialog-overlay app-dialog-type-${type}`;

                overlay.innerHTML = `
                    <div class="app-dialog-box" role="dialog" aria-modal="true">
                        <div class="app-dialog-icon-wrapper">
                            ${ICONS[type] || ICONS.info}
                        </div>
                        <h3 class="app-dialog-title">${escapeHtml(title)}</h3>
                        <div class="app-dialog-message">${escapeHtml(message)}</div>
                        <div class="app-dialog-actions">
                            <button type="button" class="app-dialog-btn app-dialog-btn-confirm" id="app-dialog-btn-ok">${escapeHtml(confirmText)}</button>
                        </div>
                    </div>
                `;

                document.body.appendChild(overlay);

                // Trigger animation
                requestAnimationFrame(() => {
                    overlay.classList.add('active');
                });

                const btnOk = overlay.querySelector('#app-dialog-btn-ok');
                if (btnOk) {
                    btnOk.focus();
                }

                let isClosed = false;
                const closeDialog = () => {
                    if (isClosed) return;
                    isClosed = true;

                    window.removeEventListener('keydown', handleKeyDown, true);
                    overlay.classList.remove('active');

                    setTimeout(() => {
                        if (overlay.parentNode) {
                            overlay.parentNode.removeChild(overlay);
                        }
                        resolve();
                    }, 220);
                };

                const handleKeyDown = (e) => {
                    if (e.key === 'Enter' || e.key === 'Escape' || e.key === 'Space') {
                        e.preventDefault();
                        e.stopPropagation();
                        closeDialog();
                    }
                };

                window.addEventListener('keydown', handleKeyDown, true);

                if (btnOk) {
                    btnOk.addEventListener('click', (e) => {
                        e.preventDefault();
                        closeDialog();
                    });
                }

                // Allow clicking backdrop to close info/success alert
                overlay.addEventListener('click', (e) => {
                    if (e.target === overlay) {
                        closeDialog();
                    }
                });
            });
        },

        /**
         * Show a confirmation dialog.
         * @param {string|Object} options
         * @param {string} [options.title="אישור פעולה"]
         * @param {string} options.message
         * @param {string} [options.confirmText="אישור"]
         * @param {string} [options.cancelText="ביטול"]
         * @param {boolean} [options.isDestructive=false]
         * @param {'question'|'warning'|'error'} [options.type]
         * @returns {Promise<boolean>} Resolves with true if confirmed, false otherwise
         */
        confirm(options) {
            let opts = {};
            if (typeof options === 'string') {
                opts.message = options;
            } else if (options && typeof options === 'object') {
                opts = Object.assign({}, options);
            }

            const message = opts.message || '';
            const isDestructive = opts.isDestructive === true || opts.isDangerous === true;
            const type = opts.type || (isDestructive ? 'warning' : 'question');
            const title = opts.title || (isDestructive ? 'אזהרה' : 'אישור פעולה');
            const confirmText = opts.confirmText || (isDestructive ? 'המשך' : 'אישור');
            const cancelText = opts.cancelText || 'ביטול';


            return new Promise((resolve) => {
                const overlay = document.createElement('div');
                overlay.className = `app-dialog-overlay app-dialog-type-${type}`;

                const confirmBtnClass = isDestructive ? 'app-dialog-btn-danger' : 'app-dialog-btn-confirm';

                overlay.innerHTML = `
                    <div class="app-dialog-box" role="dialog" aria-modal="true">
                        <div class="app-dialog-icon-wrapper">
                            ${ICONS[type] || ICONS.question}
                        </div>
                        <h3 class="app-dialog-title">${escapeHtml(title)}</h3>
                        <div class="app-dialog-message">${escapeHtml(message)}</div>
                        <div class="app-dialog-actions">
                            <button type="button" class="app-dialog-btn app-dialog-btn-cancel" id="app-dialog-btn-cancel">${escapeHtml(cancelText)}</button>
                            <button type="button" class="app-dialog-btn ${confirmBtnClass}" id="app-dialog-btn-confirm">${escapeHtml(confirmText)}</button>
                        </div>
                    </div>
                `;

                document.body.appendChild(overlay);

                requestAnimationFrame(() => {
                    overlay.classList.add('active');
                });

                const btnConfirm = overlay.querySelector('#app-dialog-btn-confirm');
                const btnCancel = overlay.querySelector('#app-dialog-btn-cancel');

                // If destructive, default focus to cancel for safety
                if (isDestructive && btnCancel) {
                    btnCancel.focus();
                } else if (btnConfirm) {
                    btnConfirm.focus();
                }

                let isClosed = false;
                const closeDialog = (result) => {
                    if (isClosed) return;
                    isClosed = true;

                    window.removeEventListener('keydown', handleKeyDown, true);
                    overlay.classList.remove('active');

                    setTimeout(() => {
                        if (overlay.parentNode) {
                            overlay.parentNode.removeChild(overlay);
                        }
                        resolve(result);
                    }, 220);
                };

                const handleKeyDown = (e) => {
                    if (e.key === 'Escape') {
                        e.preventDefault();
                        e.stopPropagation();
                        closeDialog(false);
                    } else if (e.key === 'Enter') {
                        // If cancel button is actively focused, let it cancel
                        if (document.activeElement === btnCancel) {
                            e.preventDefault();
                            e.stopPropagation();
                            closeDialog(false);
                        } else {
                            e.preventDefault();
                            e.stopPropagation();
                            closeDialog(true);
                        }
                    }
                };

                window.addEventListener('keydown', handleKeyDown, true);

                if (btnConfirm) {
                    btnConfirm.addEventListener('click', (e) => {
                        e.preventDefault();
                        closeDialog(true);
                    });
                }

                if (btnCancel) {
                    btnCancel.addEventListener('click', (e) => {
                        e.preventDefault();
                        closeDialog(false);
                    });
                }
            });
        },

        /**
         * Show a floating toast notification.
         * @param {string|Object} options
         * @param {string} [type='info']
         * @param {number} [duration=3200]
         */
        toast(options, type = 'info', duration = 3200) {
            let message = '';
            if (typeof options === 'string') {
                message = options;
            } else if (options && typeof options === 'object') {
                message = options.message || '';
                type = options.type || type;
                duration = options.duration || duration;
            }

            if (!message) return;

            const detected = detectType(message);
            const finalType = (type === 'info' && detected !== 'info') ? detected : type;

            const container = getToastContainer();
            const toastEl = document.createElement('div');
            toastEl.className = `app-toast app-toast-type-${finalType}`;

            toastEl.innerHTML = `
                <span class="app-toast-icon">${ICONS[finalType] || ICONS.info}</span>
                <span class="app-toast-text">${escapeHtml(message)}</span>
            `;

            container.appendChild(toastEl);

            let removed = false;
            const removeToast = () => {
                if (removed) return;
                removed = true;
                toastEl.classList.add('removing');
                setTimeout(() => {
                    if (toastEl.parentNode) {
                        toastEl.parentNode.removeChild(toastEl);
                    }
                }, 260);
            };

            const timer = setTimeout(removeToast, duration);
            toastEl.addEventListener('click', () => {
                clearTimeout(timer);
                removeToast();
            });
        }
    };

    // Global exports
    window.AppDialog = AppDialog;
    window.showDialog = (opts) => AppDialog.alert(opts);
    window.showConfirm = (opts) => AppDialog.confirm(opts);
    window.showToast = (msg, type, duration) => AppDialog.toast(msg, type, duration);

    // Safe polyfill/override for window.alert so no legacy alert slips through
    window.alert = function (msg) {
        return AppDialog.alert(msg);
    };

})();
