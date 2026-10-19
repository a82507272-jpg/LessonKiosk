/**
 * ==========================================================================
 * SHMA'ATA KIOSK - PIN PAD COMPONENT
 * Reusable Numeric Keypad Modal Dialog
 * ==========================================================================
 */

(function () {
    const PinPadModal = {
        /**
         * Open the PIN pad modal dialog.
         * @param {Object} options
         * @param {string} options.title - Dialog title
         * @param {string} [options.subtitle] - Explanatory text below title
         * @param {string} [options.submitText="אישור"] - Submit button label
         * @param {string} [options.cancelText="ביטול"] - Cancel button label
         * @param {string} [options.placeholder="••••"] - Input placeholder
         * @param {number} [options.maxLength=20] - Max digits allowed
         * @param {boolean} [options.mask=true] - Mask input as password
         * @returns {Promise<string|null>} - Resolves with PIN string or null if cancelled
         */
        open(options = {}) {
            if (document.querySelector('.pin-modal-overlay')) {
                return Promise.resolve(null);
            }

            return new Promise((resolve) => {
                const title = options.title || 'הזן סיסמה';
                const subtitle = options.subtitle || '';
                const submitText = options.submitText || 'אישור';
                const cancelText = options.cancelText || 'ביטול';
                const placeholder = options.placeholder || '••••';
                const maxLength = options.maxLength || 20;
                const mask = options.mask !== false;

                let currentValue = '';

                // Create overlay
                const overlay = document.createElement('div');
                overlay.className = 'pin-modal-overlay';

                overlay.innerHTML = `
                    <div class="pin-modal-box" role="dialog" aria-modal="true">
                        <h3 class="pin-modal-title">${escapeHtml(title)}</h3>
                        ${subtitle ? `<p class="pin-modal-subtitle">${escapeHtml(subtitle)}</p>` : ''}
                        
                        <div class="pin-display-container">
                            <input type="${mask ? 'password' : 'text'}" 
                                   class="pin-display-input" 
                                   readonly 
                                   placeholder="${escapeHtml(placeholder)}" 
                                   maxlength="${maxLength}"
                                   tabindex="-1">
                        </div>

                        <div class="pin-numpad-grid">
                            <button type="button" class="pin-btn" data-val="1">1</button>
                            <button type="button" class="pin-btn" data-val="2">2</button>
                            <button type="button" class="pin-btn" data-val="3">3</button>
                            <button type="button" class="pin-btn" data-val="4">4</button>
                            <button type="button" class="pin-btn" data-val="5">5</button>
                            <button type="button" class="pin-btn" data-val="6">6</button>
                            <button type="button" class="pin-btn" data-val="7">7</button>
                            <button type="button" class="pin-btn" data-val="8">8</button>
                            <button type="button" class="pin-btn" data-val="9">9</button>
                            <button type="button" class="pin-btn pin-clear" id="pin-modal-btn-clear" title="נקה">C</button>
                            <button type="button" class="pin-btn" data-val="0">0</button>
                            <button type="button" class="pin-btn pin-backspace" id="pin-modal-btn-backspace" title="מחק תו אחרון">⌫</button>
                        </div>

                        <div class="pin-modal-btn-row">
                            <button type="button" class="pin-btn-cancel" id="pin-modal-btn-cancel">${escapeHtml(cancelText)}</button>
                            <button type="button" class="pin-btn-submit" id="pin-modal-btn-submit">${escapeHtml(submitText)}</button>
                        </div>
                    </div>
                `;

                document.body.appendChild(overlay);

                const inputEl = overlay.querySelector('.pin-display-input');
                const btnSubmit = overlay.querySelector('#pin-modal-btn-submit');
                const btnCancel = overlay.querySelector('#pin-modal-btn-cancel');
                const btnClear = overlay.querySelector('#pin-modal-btn-clear');
                const btnBackspace = overlay.querySelector('#pin-modal-btn-backspace');

                // Trigger animation
                requestAnimationFrame(() => {
                    overlay.classList.add('pin-active');
                });

                const updateDisplay = () => {
                    inputEl.value = currentValue;
                };

                const appendDigit = (digit) => {
                    if (currentValue.length < maxLength) {
                        currentValue += digit;
                        updateDisplay();
                    }
                };

                const removeLastDigit = () => {
                    currentValue = currentValue.slice(0, -1);
                    updateDisplay();
                };

                const clearAll = () => {
                    currentValue = '';
                    updateDisplay();
                };

                const close = (result) => {
                    document.removeEventListener('keydown', handleKeyDown);
                    overlay.classList.remove('pin-active');
                    setTimeout(() => {
                        if (overlay.parentNode) {
                            overlay.parentNode.removeChild(overlay);
                        }
                        resolve(result);
                    }, 250);
                };

                // Grid clicks
                overlay.querySelectorAll('.pin-btn[data-val]').forEach(btn => {
                    btn.addEventListener('click', (e) => {
                        e.stopPropagation();
                        appendDigit(btn.getAttribute('data-val'));
                    });
                });

                btnClear.addEventListener('click', (e) => {
                    e.stopPropagation();
                    clearAll();
                });

                btnBackspace.addEventListener('click', (e) => {
                    e.stopPropagation();
                    removeLastDigit();
                });

                btnSubmit.addEventListener('click', (e) => {
                    e.stopPropagation();
                    close(currentValue);
                });

                btnCancel.addEventListener('click', (e) => {
                    e.stopPropagation();
                    close(null);
                });

                // Dismiss on overlay click (outside box)
                overlay.addEventListener('click', (e) => {
                    if (e.target === overlay) {
                        close(null);
                    }
                });

                // Physical keyboard support
                const handleKeyDown = (e) => {
                    if (e.key === 'Backspace') {
                        removeLastDigit();
                    } else if (e.key === 'Escape') {
                        close(null);
                    } else if (e.key === 'Enter') {
                        close(currentValue);
                    } else if (e.key === 'Delete') {
                        clearAll();
                    } else if (e.key.length === 1 && !e.ctrlKey && !e.altKey && !e.metaKey) {
                        appendDigit(e.key);
                    }
                };

                document.addEventListener('keydown', handleKeyDown);
            });
        }
    };

    function escapeHtml(str) {
        if (!str) return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    window.PinPadModal = PinPadModal;
})();
