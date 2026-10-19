/**
 * ==========================================================================
 * SHMA'ATA KIOSK - ON-SCREEN KEYBOARD (Pure UI Component)
 * Implementation of OnScreenKeyboardComponent (Section 4 in Architecture Update)
 * ==========================================================================
 */

class OnScreenKeyboardManager {
    constructor() {
        this.currentInput = null;
        this.currentLayout = 'he'; // 'he' | 'en' | 'numeric'
        this.isShift = false;
        this.container = null;
        this.board = null;
        this.isInitialized = false;
        this._blurTimeout = null;

        this.layouts = {
            he: [
                ['ק', 'ר', 'א', 'ט', 'ו', 'ן', 'ם', 'פ', 'backspace'],
                ['ש', 'ד', 'ג', 'כ', 'ע', 'י', 'ח', 'ל', 'ך', 'ף'],
                ['ז', 'ס', 'ב', 'ה', 'נ', 'מ', 'צ', 'ת', 'ץ', 'enter'],
                ['space']
            ],
            en: [
                ['q', 'w', 'e', 'r', 't', 'y', 'u', 'i', 'o', 'p', 'backspace'],
                ['a', 's', 'd', 'f', 'g', 'h', 'j', 'k', 'l'],
                ['shift', 'z', 'x', 'c', 'v', 'b', 'n', 'm', 'enter'],
                ['space']
            ],
            numeric: [
                ['1', '2', '3'],
                ['4', '5', '6'],
                ['7', '8', '9'],
                ['backspace', '0', 'enter']
            ]
        };
    }

    init() {
        if (this.isInitialized) return;

        this.container = document.createElement('div');
        this.container.className = 'osk-dock-container';
        this.container.id = 'osk-dock-container';

        // Prevent mouse clicks inside the keyboard from blurring the active input
        this.container.addEventListener('mousedown', (e) => {
            e.preventDefault();
        });

        // Header bar with layout switcher tabs and close button
        const header = document.createElement('div');
        header.className = 'osk-header-bar';

        const tabsGroup = document.createElement('div');
        tabsGroup.className = 'osk-tabs-group';

        const tabHe = this.createTabBtn('עברית', 'he');
        const tabEn = this.createTabBtn('English', 'en');
        const tabNum = this.createTabBtn('123', 'numeric');

        tabsGroup.appendChild(tabHe);
        tabsGroup.appendChild(tabEn);
        tabsGroup.appendChild(tabNum);

        const closeBtn = document.createElement('button');
        closeBtn.className = 'osk-close-btn';
        closeBtn.type = 'button';
        closeBtn.innerHTML = '<span>סגור</span> <span style="font-size:1.1rem;">✕</span>';
        closeBtn.addEventListener('click', (e) => {
            e.preventDefault();
            this.close();
        });

        header.appendChild(tabsGroup);
        header.appendChild(closeBtn);
        this.container.appendChild(header);

        // Keys board container
        this.board = document.createElement('div');
        this.board.className = 'osk-keys-board';
        this.container.appendChild(this.board);

        document.body.appendChild(this.container);

        // Global events:
        // 1. Detect clicks/taps outside current input and outside keyboard container
        document.addEventListener('pointerdown', (e) => {
            if (!this.isOpen()) return;

            // If click is on the current input or within it, stay open
            if (this.currentInput && (this.currentInput === e.target || this.currentInput.contains(e.target))) {
                return;
            }

            // If click is within the keyboard container itself, stay open
            if (this.container && this.container.contains(e.target)) {
                return;
            }

            // If click is on another input/textarea or label, let that element's focus/click take over
            if (e.target && (e.target.tagName === 'INPUT' || e.target.tagName === 'TEXTAREA')) {
                return;
            }
            if (e.target && typeof e.target.closest === 'function' && e.target.closest('label')) {
                return;
            }

            // Clicked outside: close keyboard and blur input
            this.close();
        }, true);

        // 2. Escape key closes keyboard
        document.addEventListener('keydown', (e) => {
            if (e.key === 'Escape' && this.isOpen()) {
                this.close();
            }
        });

        // 3. Document focusout: detect when active element loses focus (Tab key, programmatic, dialog close)
        document.addEventListener('focusout', (e) => {
            if (!this.isOpen()) return;
            if (this.currentInput && e.target === this.currentInput) {
                this.handleInputBlur(this.currentInput);
            }
        });

        this.isInitialized = true;
    }

    createTabBtn(label, layoutKey) {
        const btn = document.createElement('button');
        btn.className = `osk-tab-btn ${this.currentLayout === layoutKey ? 'active' : ''}`;
        btn.type = 'button';
        btn.textContent = label;
        btn.dataset.layout = layoutKey;
        btn.addEventListener('click', (e) => {
            e.preventDefault();
            this.switchLayout(layoutKey);
            if (this.currentInput) {
                this.currentInput.focus();
            }
        });
        return btn;
    }

    switchLayout(layoutKey) {
        this.currentLayout = layoutKey;
        if (this.container) {
            this.container.querySelectorAll('.osk-tab-btn').forEach(btn => {
                if (btn.dataset.layout === layoutKey) {
                    btn.classList.add('active');
                } else {
                    btn.classList.remove('active');
                }
            });
        }
        this.renderKeys();
    }

    renderKeys() {
        if (!this.board) return;
        this.board.innerHTML = '';

        const rows = this.layouts[this.currentLayout];
        if (this.currentLayout === 'numeric') {
            const numContainer = document.createElement('div');
            numContainer.className = 'osk-numpad-container';

            rows.forEach(row => {
                const rowEl = document.createElement('div');
                rowEl.className = 'osk-numpad-row';
                row.forEach(keyVal => {
                    rowEl.appendChild(this.createKeyButton(keyVal, true));
                });
                numContainer.appendChild(rowEl);
            });
            this.board.appendChild(numContainer);
            return;
        }

        rows.forEach(row => {
            const rowEl = document.createElement('div');
            rowEl.className = 'osk-row';

            row.forEach(keyVal => {
                rowEl.appendChild(this.createKeyButton(keyVal, false));
            });

            this.board.appendChild(rowEl);
        });
    }

    createKeyButton(keyVal, isNumpad = false) {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = `osk-key ${isNumpad ? 'osk-numpad-key' : ''}`;

        if (keyVal === 'backspace') {
            btn.classList.add('osk-key-action', 'osk-key-backspace');
            btn.innerHTML = '⌫';
            btn.title = 'מחיקה';
            btn.addEventListener('click', (e) => {
                e.preventDefault();
                this.handleBackspace();
            });
        } else if (keyVal === 'enter') {
            btn.classList.add('osk-key-action', 'osk-key-enter');
            btn.textContent = 'אישור ✓';
            btn.addEventListener('click', (e) => {
                e.preventDefault();
                this.handleEnter();
            });
        } else if (keyVal === 'shift') {
            btn.classList.add('osk-key-action');
            btn.textContent = this.isShift ? '⇧ CAPS' : '⇧ Shift';
            btn.addEventListener('click', (e) => {
                e.preventDefault();
                this.isShift = !this.isShift;
                this.renderKeys();
                if (this.currentInput) {
                    this.currentInput.focus();
                }
            });
        } else if (keyVal === 'space') {
            btn.classList.add('osk-key-space');
            btn.textContent = 'רווח';
            btn.addEventListener('click', (e) => {
                e.preventDefault();
                this.insertChar(' ');
            });
        } else {
            let displayChar = keyVal;
            if (this.currentLayout === 'en') {
                displayChar = this.isShift ? keyVal.toUpperCase() : keyVal.toLowerCase();
            }
            btn.textContent = displayChar;
            btn.addEventListener('click', (e) => {
                e.preventDefault();
                this.insertChar(displayChar);
            });
        }

        return btn;
    }

    insertChar(char) {
        if (!this.currentInput) return;

        const input = this.currentInput;
        const start = input.selectionStart ?? input.value.length;
        const end = input.selectionEnd ?? input.value.length;
        const val = input.value;

        input.value = val.substring(0, start) + char + val.substring(end);
        input.selectionStart = input.selectionEnd = start + char.length;

        input.dispatchEvent(new Event('input', { bubbles: true }));
        input.dispatchEvent(new Event('change', { bubbles: true }));
        input.focus();
    }

    handleBackspace() {
        if (!this.currentInput) return;

        const input = this.currentInput;
        const start = input.selectionStart ?? input.value.length;
        const end = input.selectionEnd ?? input.value.length;
        const val = input.value;

        if (start === end) {
            if (start > 0) {
                input.value = val.substring(0, start - 1) + val.substring(end);
                input.selectionStart = input.selectionEnd = start - 1;
            }
        } else {
            input.value = val.substring(0, start) + val.substring(end);
            input.selectionStart = input.selectionEnd = start;
        }

        input.dispatchEvent(new Event('input', { bubbles: true }));
        input.dispatchEvent(new Event('change', { bubbles: true }));
        input.focus();
    }

    handleEnter() {
        if (!this.currentInput) return;

        const input = this.currentInput;
        input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', keyCode: 13, bubbles: true }));
        this.close();
    }

    handleInputBlur(inputElement) {
        if (this._blurTimeout) {
            clearTimeout(this._blurTimeout);
        }
        this._blurTimeout = setTimeout(() => {
            this._blurTimeout = null;
            if (this.currentInput === inputElement) {
                if (document.activeElement !== inputElement && (!this.container || !this.container.contains(document.activeElement))) {
                    this.close();
                }
            }
        }, 120);
    }

    /**
     * מחבר את המקלדת לשדה קלט ספציפי
     * @param {HTMLInputElement|HTMLTextAreaElement} inputElement
     * @param {Object} options { layout: 'he' | 'en' | 'numeric' }
     */
    attach(inputElement, options = {}) {
        if (!inputElement) return;

        inputElement.addEventListener('focus', () => {
            this.open(inputElement, options);
        });

        inputElement.addEventListener('click', () => {
            this.open(inputElement, options);
        });

        if (!inputElement.__oskBlurBound) {
            inputElement.__oskBlurBound = true;
            inputElement.addEventListener('blur', () => {
                this.handleInputBlur(inputElement);
            });
        }
    }

    open(inputElement, options = {}) {
        this.init();

        if (this._blurTimeout) {
            clearTimeout(this._blurTimeout);
            this._blurTimeout = null;
        }

        const isAlreadyOpenForThisInput = (this.currentInput === inputElement && this.container?.classList.contains('active'));
        this.currentInput = inputElement;

        if (inputElement && !inputElement.__oskBlurBound) {
            inputElement.__oskBlurBound = true;
            inputElement.addEventListener('blur', () => {
                this.handleInputBlur(inputElement);
            });
        }

        if (!isAlreadyOpenForThisInput) {
            const preferredLayout = options.layout || (inputElement.type === 'number' || inputElement.dataset.keyboard === 'numeric' ? 'numeric' : 'he');
            this.switchLayout(preferredLayout);
        }

        this.container.classList.add('active');
    }

    close() {
        if (this._blurTimeout) {
            clearTimeout(this._blurTimeout);
            this._blurTimeout = null;
        }
        if (this.container) {
            this.container.classList.remove('active');
        }
        if (this.currentInput) {
            const el = this.currentInput;
            this.currentInput = null;
            if (document.activeElement === el) {
                el.blur();
            }
        }
    }

    isOpen() {
        return !!(this.container && this.container.classList.contains('active'));
    }
}

// Global Singleton Instance
window.OnScreenKeyboard = new OnScreenKeyboardManager();
