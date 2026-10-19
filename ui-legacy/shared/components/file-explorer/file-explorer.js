/**
 * ==========================================================================
 * SHMA'ATA KIOSK - FILE EXPLORER COMPONENT
 * Reusable File & Folder Explorer (Inline Mount, Modal Open, & Host Attach)
 * Implementation of Section 2 & 6 in Architecture Update
 * ==========================================================================
 */

class FileExplorerInstance {
    constructor(containerOrElements, options = {}) {
        const isElement = containerOrElements && typeof containerOrElements.appendChild === 'function';
        this.isAttached = !isElement || options.isAttached === true;
        this.container = this.isAttached ? null : containerOrElements;
        this.elements = this.isAttached ? (containerOrElements || {}) : null;

        this.options = Object.assign({
            mode: 'both', // 'file' | 'folder' | 'both'
            allowMultiple: true,
            allowFolderSelection: true,
            allowedExtensions: null,
            startPath: '',
            rootConstraint: null,
            allowedUsbRoot: null,
            managementActions: { createFolder: false, rename: false, delete: false },
            title: 'סייר קבצים',
            confirmText: 'בחר',
            showSidebarTree: true,
            showActionButtons: true,
            sortField: 'name',
            sortAsc: true,
            isKioskLayout: false,
            checkBlockedFolder: null,
            getFileExtraDetails: null,
            onSelectionChange: null,
            onNavigate: null
        }, options);

        this.currentPath = this.options.startPath || (this.options.rootConstraint || '');
        this.currentData = { folders: [], files: [] };
        this.selectedPaths = new Set();
        this.cachedPasswords = new Map();
        this.filterText = '';
        this.activePwdCallback = null;
        this.sortField = this.options.sortField || 'name';
        this.sortAsc = this.options.sortAsc !== false;

        this._loadSequence = 0;

        if (this.isAttached) {
            this.initAttachedDOM(this.elements);
            if (this.options.startPath) {
                this.loadCurrentFolder();
            }
        } else {
            this.initDOM();
            this.loadCurrentFolder();
        }
    }

    initDOM() {
        this.container.innerHTML = `
            <div class="file-explorer-root">
                <!-- Top Toolbar -->
                <div class="fe-top-bar">
                    <div class="fe-breadcrumbs-box" id="fe-breadcrumbs"></div>
                    
                    <div class="fe-search-box">
                        <svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" style="color:var(--gold-primary, #C99A3E);">
                            <path d="M15.5 14h-.79l-.28-.27A6.471 6.471 0 0 0 16 9.5 6.5 6.5 0 1 0 9.5 16c1.61 0 3.09-.59 4.23-1.57l.27.28v.79l5 4.99L20.49 19l-4.99-5zm-6 0C7.01 14 5 11.99 5 9.5S7.01 5 9.5 5 14 7.01 14 9.5 11.99 14 9.5 14z"/>
                        </svg>
                        <input type="text" class="fe-search-input" id="fe-filter-input" placeholder="סינון קבצים בתיקייה זו...">
                    </div>

                    <div class="fe-mgmt-toolbar" id="fe-mgmt-toolbar"></div>
                    <button type="button" class="fe-modal-close-btn" id="fe-modal-close-btn" title="סגירה" style="background:none; border:none; color:var(--gold-primary, #C99A3E); font-size:1.6rem; cursor:pointer; padding:0 8px; line-height:1; display:flex; align-items:center; justify-content:center;">✕</button>
                </div>

                <!-- Main Body -->
                <div class="fe-body-layout">
                    <div class="fe-sidebar-tree" id="fe-sidebar-tree" style="${this.options.showSidebarTree ? '' : 'display:none;'}">
                        <div class="fe-tree-title">
                            <span>עץ תיקיות</span>
                        </div>
                        <div id="fe-tree-nodes"></div>
                    </div>

                    <div class="fe-content-pane">
                        <div class="fe-table-scroll">
                            <table class="fe-files-table">
                                <thead>
                                    <tr>
                                        ${this.options.allowMultiple ? '<th style="width:44px; text-align:center;"><input type="checkbox" class="fe-chk" id="fe-chk-all"></th>' : ''}
                                        <th class="fe-th-sortable" data-sort="name">שם <span class="fe-sort-icon" id="fe-sort-icon-name"></span></th>
                                        <th class="fe-th-sortable" data-sort="type" style="width:100px;">סוג <span class="fe-sort-icon" id="fe-sort-icon-type"></span></th>
                                        <th class="fe-col-duration fe-th-sortable" data-sort="duration">אורך <span class="fe-sort-icon" id="fe-sort-icon-duration"></span></th>
                                        <th class="fe-th-sortable" data-sort="size" style="width:100px;">גודל <span class="fe-sort-icon" id="fe-sort-icon-size"></span></th>
                                        <th class="fe-th-sortable" data-sort="date" style="width:140px;">תאריך <span class="fe-sort-icon" id="fe-sort-icon-date"></span></th>
                                    </tr>
                                </thead>
                                <tbody id="fe-table-body"></tbody>
                            </table>
                        </div>
                    </div>
                </div>

                <!-- Bottom Action Footer -->
                <div class="fe-bottom-bar" id="fe-bottom-bar">
                    <div class="fe-summary-text" id="fe-summary-text">0 פריטים נבחרו</div>
                    <div class="fe-actions-group" id="fe-actions-group" style="${this.options.showActionButtons ? '' : 'display:none;'}">
                        <button type="button" class="fe-btn-cancel" id="fe-btn-cancel">ביטול</button>
                        <button type="button" class="fe-btn-confirm" id="fe-btn-confirm">${this.options.confirmText}</button>
                    </div>
                </div>

                <!-- Inline Password Dialog (Hidden by default) -->
                <div class="fe-pwd-dialog" id="fe-pwd-dialog" style="display:none;">
                    <div style="font-family:var(--font-serif); font-size:1.3rem; color:var(--text-gold-title,#e9cf87); font-weight:700;">
                        🔒 תיקייה מוגנת - קוד אחראי
                    </div>
                    <div style="font-size:0.95rem; color:var(--text-secondary,#9aa5b8);">
                        הזן את קוד האחראי כדי לצפות בתוכנה
                    </div>
                    <input type="password" class="fe-pwd-input" id="fe-pwd-input" placeholder="••••" maxlength="30" data-keyboard="numeric">
                    <div style="display:flex; gap:10px; justify-content:center;">
                        <button type="button" class="fe-btn-cancel" id="fe-pwd-cancel" style="padding:6px 16px;">ביטול</button>
                        <button type="button" class="fe-btn-confirm" id="fe-pwd-submit" style="padding:6px 20px; font-size:1rem;">כניסה ✓</button>
                    </div>
                </div>
            </div>
        `;

        this.elBreadcrumbs = this.container.querySelector('#fe-breadcrumbs');
        this.elFilterInput = this.container.querySelector('#fe-filter-input');
        this.elMgmtToolbar = this.container.querySelector('#fe-mgmt-toolbar');
        this.elTreeNodes = this.container.querySelector('#fe-tree-nodes');
        this.elTableBody = this.container.querySelector('#fe-table-body');
        this.elSummary = this.container.querySelector('#fe-summary-text');
        this.elChkAll = this.container.querySelector('#fe-chk-all');
        this.elBtnConfirm = this.container.querySelector('#fe-btn-confirm');
        this.elBtnCancel = this.container.querySelector('#fe-btn-cancel');
        this.elPwdDialog = this.container.querySelector('#fe-pwd-dialog');
        this.elPwdInput = this.container.querySelector('#fe-pwd-input');

        // Attach OnScreenKeyboard to filter and password inputs
        if (window.OnScreenKeyboard) {
            window.OnScreenKeyboard.attach(this.elFilterInput, { layout: 'he' });
            window.OnScreenKeyboard.attach(this.elPwdInput, { layout: 'numeric' });
        }

        // Search Filter Event
        this.elFilterInput.addEventListener('input', (e) => {
            this.filterText = e.target.value.trim().toLowerCase();
            this.renderTable();
        });

        // Select All Checkbox
        if (this.elChkAll) {
            this.elChkAll.addEventListener('change', (e) => {
                this.toggleSelectAll(e.target.checked);
            });
        }

        // Setup Management Buttons
        this.setupManagementToolbar();
        this.setupPasswordDialogEvents();

        // Sortable Header Clicks
        this.container.querySelectorAll('.fe-th-sortable').forEach(th => {
            th.addEventListener('click', () => {
                const field = th.getAttribute('data-sort');
                if (field) {
                    this.sortBy(field);
                }
            });
        });

        // Modal close button
        const closeBtn = this.container.querySelector('#fe-modal-close-btn');
        if (closeBtn && this.elBtnCancel) {
            closeBtn.addEventListener('click', () => this.elBtnCancel.click());
        }
    }

    initAttachedDOM(elements) {
        this.elBreadcrumbs = elements.breadcrumbs || null;
        this.elFilterInput = elements.filterInput || null;
        this.elClearFilter = elements.clearFilterBtn || null;
        this.elTableBody = elements.tableBody || null;
        this.elSummary = elements.summary || null;
        this.elChkAll = elements.selectAll || null;
        this.elTitle = elements.folderTitle || null;
        this.elBtnBack = elements.backButton || null;
        this.sortHeaders = elements.sortHeaders || null;

        if (this.elFilterInput) {
            this.elFilterInput.addEventListener('input', (e) => {
                this.filterText = e.target.value.trim().toLowerCase();
                if (this.elClearFilter) {
                    this.elClearFilter.style.display = this.filterText ? 'block' : 'none';
                }
                this.renderTable();
            });
            if (window.OnScreenKeyboard) {
                window.OnScreenKeyboard.attach(this.elFilterInput, { layout: 'he' });
            }
        }

        if (this.elClearFilter) {
            this.elClearFilter.addEventListener('click', () => {
                if (this.elFilterInput) this.elFilterInput.value = '';
                this.filterText = '';
                this.elClearFilter.style.display = 'none';
                this.renderTable();
            });
        }

        if (this.elChkAll) {
            this.elChkAll.addEventListener('change', (e) => {
                this.toggleSelectAll(e.target.checked);
            });
        }

        if (this.elBtnBack && !this.options.isKioskLayout) {
            this.elBtnBack.addEventListener('click', () => {
                this.navigateBack();
            });
        }

        if (this.sortHeaders) {
            const list = Array.isArray(this.sortHeaders) ? this.sortHeaders : Array.from(this.sortHeaders);
            list.forEach(th => {
                th.addEventListener('click', () => {
                    const field = th.getAttribute('data-sort');
                    if (field) {
                        this.sortBy(field);
                    }
                });
            });
        }
    }

    setupManagementToolbar() {
        const mgmt = this.options.managementActions;
        if (!mgmt || (!mgmt.createFolder && !mgmt.rename && !mgmt.delete) || !this.elMgmtToolbar) {
            return;
        }

        if (mgmt.createFolder) {
            const btnNew = document.createElement('button');
            btnNew.className = 'fe-tool-btn';
            btnNew.type = 'button';
            btnNew.innerHTML = '<span>+ תיקייה חדשה</span>';
            btnNew.addEventListener('click', () => this.promptCreateFolder());
            this.elMgmtToolbar.appendChild(btnNew);
        }

        if (mgmt.rename) {
            const btnRename = document.createElement('button');
            btnRename.className = 'fe-tool-btn';
            btnRename.type = 'button';
            btnRename.innerHTML = '<span>✎ שנה שם</span>';
            btnRename.addEventListener('click', () => this.promptRename());
            this.elMgmtToolbar.appendChild(btnRename);
        }

        if (mgmt.delete) {
            const btnDel = document.createElement('button');
            btnDel.className = 'fe-tool-btn fe-tool-btn-danger';
            btnDel.type = 'button';
            btnDel.innerHTML = '<span>🗑 מחק</span>';
            btnDel.addEventListener('click', () => this.promptDelete());
            this.elMgmtToolbar.appendChild(btnDel);
        }
    }

    setupPasswordDialogEvents() {
        if (!this.container) return;
        const cancelBtn = this.container.querySelector('#fe-pwd-cancel');
        const submitBtn = this.container.querySelector('#fe-pwd-submit');
        if (!cancelBtn || !submitBtn) return;

        cancelBtn.addEventListener('click', () => {
            if (this.elPwdDialog) this.elPwdDialog.style.display = 'none';
            if (window.OnScreenKeyboard) window.OnScreenKeyboard.close();
            if (this.activePwdCallback) this.activePwdCallback(null);
        });

        const doSubmit = () => {
            const pwd = this.elPwdInput ? this.elPwdInput.value : '';
            if (this.elPwdDialog) this.elPwdDialog.style.display = 'none';
            if (window.OnScreenKeyboard) window.OnScreenKeyboard.close();
            if (this.activePwdCallback) this.activePwdCallback(pwd);
        };

        submitBtn.addEventListener('click', doSubmit);
        if (this.elPwdInput) {
            this.elPwdInput.addEventListener('keydown', (e) => {
                if (e.key === 'Enter') doSubmit();
            });
        }
    }

    async loadCurrentFolder() {
        const seq = ++this._loadSequence;
        const norm = (this.currentPath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
        const pwd = this.cachedPasswords.get(this.currentPath) ||
                    this.cachedPasswords.get(norm) ||
                    (window.state && window.state.supervisorPin) ||
                    (window.getPasswordForFolder ? window.getPasswordForFolder(this.currentPath) : null);

        try {
            const res = this.options.dataLoader
                ? await this.options.dataLoader(this.currentPath, pwd)
                : await window.bridge.send('browseFolder', {
                    path: this.currentPath,
                    mode: this.options.mode,
                    allowedExtensions: this.options.allowedExtensions,
                    allowedUsbRoot: this.options.allowedUsbRoot,
                    password: pwd
                });

            if (seq !== this._loadSequence) {
                return;
            }

            if (res) {
                this.currentData = {
                    folders: res.folders || [],
                    files: res.files || [],
                    isProtected: !!res.isProtected
                };
                this.renderBreadcrumbs();
                this.renderTree();
                this.renderTable();
                this.updateSelectionSummary();
                this.updateNavigationControls();

                if (this.options.onNavigate) {
                    this.options.onNavigate(this.currentPath, this.currentData);
                }
            }
        } catch (err) {
            if (seq !== this._loadSequence) {
                return;
            }
            const isUnauthorized = (err.message && (err.message.includes('מוגנת') || err.message.includes('Unauthorized') || err.message.includes('סיסמה') || err.message.includes('נדחתה'))) || err.errorType === 'UnauthorizedFolderAccess';

            if (isUnauthorized) {
                if (this.options.checkBlockedFolder && this.options.checkBlockedFolder({ path: this.currentPath, name: this.getCurrentFolderName() })) {
                    await this.navigateTo('');
                    return;
                }

                // Show password prompt
                await this.promptFolderPassword(this.currentPath, async (enteredPwd) => {
                    if (enteredPwd) {
                        this.cachedPasswords.set(this.currentPath, enteredPwd);
                        await this.loadCurrentFolder();
                    } else if (this.isAttached) {
                        await this.navigateTo('');
                    }
                });
            } else {
                console.error('שגיאה בטעינת תיקייה בסייר:', err);
                if (window.showDialog) {
                    window.showDialog('שגיאה בטעינת תיקייה בסייר: ' + (err.message || err));
                }
            }
        }
    }

    loadFolderTree(targetPath = null) {
        if (targetPath !== null) {
            return this.navigateTo(targetPath);
        }
        return this.loadCurrentFolder();
    }

    async promptFolderPassword(folderOrPath, callback) {
        const folderPath = typeof folderOrPath === 'string' ? folderOrPath : (folderOrPath.path || folderOrPath.relativePath);
        const folderName = typeof folderOrPath === 'string' ? folderOrPath.split(/[\\/]/).pop() : (folderOrPath.name || folderPath);

        if ((this.options.isKioskLayout || this.options.usePinPadModal) && window.PinPadModal) {
            try {
                const pin = await window.PinPadModal.open({
                    title: 'תיקייה מוגנת - קוד אחראי',
                    subtitle: `הזן/י קוד אחראי לצפייה בתיקייה '${folderName || 'שיעורים'}'`,
                    submitText: 'אישור כניסה'
                });
                if (!pin) {
                    if (callback) callback(null);
                    return;
                }

                const res = await window.bridge.send('verifyFolderPassword', {
                    folderPath: folderPath,
                    password: pin
                });

                if (res && res.isValid) {
                    const normPath = (folderPath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
                    this.cachedPasswords.set(normPath, pin);
                    this.cachedPasswords.set(folderPath, pin);
                    if (window.state && window.state.folderPasswords) {
                        window.state.folderPasswords.set(normPath, pin);
                        window.state.folderPasswords.set(folderPath, pin);
                        window.state.folderPasswords.set('', pin);
                        window.state.supervisorPin = pin;
                    }
                    if (callback) {
                        callback(pin);
                    } else {
                        await this.navigateTo(folderPath);
                    }
                } else {
                    if (window.showDialog) {
                        await window.showDialog({ title: 'אימות קוד אחראי', message: 'קוד אחראי שגוי! הגישה נדחתה.', type: 'error' });
                    }
                    if (callback) callback(null);
                }
            } catch (e) {
                console.error('Password verification error:', e);
                if (callback) callback(null);
            }
            return;
        }

        // Standalone inline password dialog
        this.activePwdCallback = callback;
        if (this.elPwdInput && this.elPwdDialog) {
            this.elPwdInput.value = '';
            this.elPwdDialog.style.display = 'flex';
            this.elPwdInput.focus();
            if (window.OnScreenKeyboard) {
                window.OnScreenKeyboard.open(this.elPwdInput, { layout: 'numeric' });
            }
        }
    }

    isFolderUnlocked(folderPath) {
        if (!folderPath) return true;
        const norm = folderPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
        if (this.cachedPasswords.has(folderPath) || this.cachedPasswords.has(norm)) return true;
        if (window.isFolderUnlocked && window.isFolderUnlocked(folderPath)) return true;
        return false;
    }

    renderBreadcrumbs(forcedPath = null) {
        if (!this.elBreadcrumbs) return;
        this.elBreadcrumbs.innerHTML = '';
        const current = forcedPath !== null ? forcedPath : this.currentPath;
        const normCurrent = (current || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');

        if (this.options.isKioskLayout) {
            const rootCrumb = document.createElement('span');
            rootCrumb.className = `crumb ${normCurrent === '' ? 'crumb-active' : ''}`;
            rootCrumb.textContent = this.options.title || 'שיעורים';
            rootCrumb.onclick = () => this.navigateTo('');
            this.elBreadcrumbs.appendChild(rootCrumb);

            if (!normCurrent) return;

            const parts = normCurrent.split('/').filter(Boolean);
            let cumulative = '';
            parts.forEach((part, idx) => {
                cumulative = cumulative ? `${cumulative}/${part}` : part;
                const sep = document.createElement('span');
                sep.textContent = ' > ';
                sep.style.color = 'var(--gold-primary, #C99A3E)';
                sep.style.margin = '0 6px';
                this.elBreadcrumbs.appendChild(sep);

                const crumb = document.createElement('span');
                crumb.className = `crumb ${idx === parts.length - 1 ? 'crumb-active' : ''}`;
                crumb.textContent = part;
                const targetPath = cumulative;
                crumb.onclick = async () => {
                    await this.navigateTo(targetPath);
                };
                this.elBreadcrumbs.appendChild(crumb);
            });
            return;
        }

        // Standard mount mode breadcrumbs
        const root = this.options.rootConstraint || '';
        const homeItem = document.createElement('span');
        homeItem.className = 'fe-crumb-item';
        homeItem.textContent = this.options.title || 'שורש';
        homeItem.addEventListener('click', () => {
            this.navigateTo(root);
        });
        this.elBreadcrumbs.appendChild(homeItem);

        if (!this.currentPath || this.currentPath === root) {
            return;
        }

        let rel = this.currentPath;
        if (root && rel.startsWith(root)) {
            rel = rel.substring(root.length);
        }
        const parts = rel.split(/[\\/]/).filter(Boolean);

        let accumulated = root;
        parts.forEach(part => {
            const sep = document.createElement('span');
            sep.className = 'fe-crumb-sep';
            sep.textContent = '>';
            this.elBreadcrumbs.appendChild(sep);

            accumulated = accumulated ? `${accumulated}/${part}` : part;
            const targetPath = accumulated;

            const partItem = document.createElement('span');
            partItem.className = 'fe-crumb-item';
            partItem.textContent = part;
            partItem.addEventListener('click', () => {
                this.navigateTo(targetPath);
            });
            this.elBreadcrumbs.appendChild(partItem);
        });
    }

    renderTree() {
        if (!this.options.showSidebarTree || !this.elTreeNodes) return;
        this.elTreeNodes.innerHTML = '';

        const currentFolderBtn = document.createElement('div');
        currentFolderBtn.className = 'fe-tree-node active';
        currentFolderBtn.innerHTML = `<span>📂</span> <span>${this.getCurrentFolderName() || 'תיקייה נוכחית'}</span>`;
        this.elTreeNodes.appendChild(currentFolderBtn);

        this.currentData.folders.forEach(f => {
            const node = document.createElement('div');
            node.className = 'fe-tree-node';
            node.innerHTML = `
                <span class="node-expander">▶</span>
                <span>${f.isProtected ? '🔒' : '📁'}</span>
                <span>${f.name}</span>
            `;
            node.addEventListener('click', () => {
                this.navigateTo(f.path);
            });
            this.elTreeNodes.appendChild(node);
        });
    }

    sortBy(field) {
        if (this.sortField === field) {
            this.sortAsc = !this.sortAsc;
        } else {
            this.sortField = field;
            this.sortAsc = true;
        }
        if (this.options.isKioskLayout && window.state) {
            window.state.sortField = this.sortField;
            window.state.sortAsc = this.sortAsc;
        }
        this.renderTable();
    }

    updateSortHeaders() {
        if (this.options.isKioskLayout && window.state) {
            this.sortField = window.state.sortField || this.sortField || 'name';
            this.sortAsc = window.state.sortAsc !== undefined ? window.state.sortAsc : this.sortAsc;
        }
        const fields = ['name', 'duration', 'size', 'date', 'type'];
        fields.forEach(f => {
            const iconId = this.options.isKioskLayout ? `sort-icon-${f}` : `fe-sort-icon-${f}`;
            const icon = (this.container || document).querySelector(`#${iconId}`);
            if (icon) {
                if (this.sortField === f) {
                    icon.textContent = this.sortAsc ? '▲' : '▼';
                } else {
                    icon.textContent = '';
                }
            }
        });
    }

    sortItems(items, field, asc, isFolder) {
        return [...items].sort((a, b) => {
            let valA, valB;
            if (field === 'name') {
                valA = (isFolder ? (a.name || a.Name || '') : (a.fileName || a.FileName || a.name || a.Name || '')).toLowerCase();
                valB = (isFolder ? (b.name || b.Name || '') : (b.fileName || b.FileName || b.name || b.Name || '')).toLowerCase();
                return asc ? valA.localeCompare(valB, 'he') : valB.localeCompare(valA, 'he');
            } else if (field === 'size') {
                valA = isFolder ? 0 : Number(a.sizeBytes ?? a.SizeBytes ?? a.fileSizeBytes ?? a.size ?? 0);
                valB = isFolder ? 0 : Number(b.sizeBytes ?? b.SizeBytes ?? b.fileSizeBytes ?? b.size ?? 0);
                return asc ? (valA - valB) : (valB - valA);
            } else if (field === 'date') {
                const rawA = a.lastModified || a.LastModified || null;
                const rawB = b.lastModified || b.LastModified || null;
                valA = rawA ? new Date(rawA).getTime() : 0;
                valB = rawB ? new Date(rawB).getTime() : 0;
                return asc ? (valA - valB) : (valB - valA);
            } else if (field === 'type') {
                valA = isFolder ? 'folder' : (a.fileExtension || a.FileExtension || '').toLowerCase();
                valB = isFolder ? 'folder' : (b.fileExtension || b.FileExtension || '').toLowerCase();
                return asc ? valA.localeCompare(valB) : valB.localeCompare(valA);
            } else if (field === 'duration') {
                valA = isFolder ? '' : (a.duration || a.formattedDuration || '');
                valB = isFolder ? '' : (b.duration || b.formattedDuration || '');
                return asc ? valA.localeCompare(valB) : valB.localeCompare(valA);
            }
            return 0;
        });
    }

    renderTable() {
        if (!this.elTableBody) return;
        this.elTableBody.innerHTML = '';
        this.updateSortHeaders();

        let visibleFolders = this.currentData.folders || [];
        let visibleFiles = this.currentData.files || [];

        if (this.filterText) {
            visibleFolders = visibleFolders.filter(f => (f.name || f.Name || '').toLowerCase().includes(this.filterText));
            visibleFiles = visibleFiles.filter(f => (f.fileName || f.FileName || f.name || f.Name || '').toLowerCase().includes(this.filterText));
        }

        if (visibleFolders.length === 0 && visibleFiles.length === 0) {
            const emptyTr = document.createElement('tr');
            const colSpan = this.options.isKioskLayout ? 5 : (this.options.allowMultiple ? 6 : 5);
            const emptyMsg = this.filterText ? 'לא נמצאו פריטים התואמים לסינון.' : (this.options.isKioskLayout ? 'אין קבצים בתיקייה זו.' : 'תיקייה זו ריקה');
            emptyTr.innerHTML = `<td colspan="${colSpan}" class="text-center text-muted" style="text-align:center; padding:30px; color:var(--text-secondary,#9aa5b8);">${emptyMsg}</td>`;
            this.elTableBody.appendChild(emptyTr);
            if (this.elChkAll) this.elChkAll.checked = false;
            return;
        }

        const sortedFolders = this.sortItems(visibleFolders, this.sortField, this.sortAsc, true);
        const sortedFiles = this.sortItems(visibleFiles, this.sortField, this.sortAsc, false);

        // 1. Render subfolders first
        sortedFolders.forEach(f => {
            const pathKey = f.path || f.relativePath;
            const isSelected = this.selectedPaths.has(pathKey);
            const tr = document.createElement('tr');
            tr.className = `folder-row${isSelected ? ' selected' : ''}`;

            const isBlocked = f.isProtected && this.options.checkBlockedFolder && this.options.checkBlockedFolder(f, false);
            const lockIcon = f.isProtected ? ' 🔒' : '';

            if (this.options.isKioskLayout) {
                // RTL Kiosk order: [Checkbox] -> [שם] -> [אורך] -> [גודל] -> [תאריך]
                tr.innerHTML = `
                    <td class="th-chk"><input type="checkbox" class="gold-checkbox folder-chk item-chk fe-chk" data-path="${pathKey}" ${isSelected ? 'checked' : ''} ${isBlocked ? 'disabled title="תיקייה מוגנת - חסומה להעתקה"' : ''}></td>
                    <td><span class="folder-name-text">📁 ${this.escapeHtml(f.name)}${lockIcon}</span></td>
                    <td style="text-align: center; color: var(--text-secondary);">--</td>
                    <td style="color: var(--text-secondary);">--</td>
                    <td style="direction: ltr; text-align: right; color: var(--text-secondary);">--</td>
                `;
            } else {
                tr.innerHTML = `
                    ${this.options.allowMultiple ? `<td style="text-align:center;"><input type="checkbox" class="fe-chk fe-item-chk folder-chk item-chk" data-path="${pathKey}" ${isSelected ? 'checked' : ''}></td>` : ''}
                    <td style="font-weight:600; color:var(--text-gold-title,#e9cf87);">${f.isProtected ? '🔒 ' : '📁 '}${this.escapeHtml(f.name)}</td>
                    <td><span class="fe-badge-type fe-badge-folder">תיקייה</span></td>
                    <td class="fe-col-duration" style="color:var(--text-secondary,#8FA4BC);">--</td>
                    <td>--</td>
                    <td>--</td>
                `;
            }

            const chk = tr.querySelector('.folder-chk, .fe-chk');

            const handleFolderNav = async () => {
                if (this.options.checkBlockedFolder && this.options.checkBlockedFolder(f, true)) {
                    return;
                }
                if (f.isProtected && !this.isFolderUnlocked(pathKey)) {
                    await this.promptFolderPassword(f, async (enteredPwd) => {
                        if (enteredPwd) {
                            const norm = (pathKey || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
                            this.cachedPasswords.set(pathKey, enteredPwd);
                            this.cachedPasswords.set(norm, enteredPwd);
                            await this.navigateTo(pathKey);
                        }
                    });
                } else {
                    await this.navigateTo(pathKey);
                }
            };

            // Single click on folder row outside checkbox navigates directly into folder
            tr.addEventListener('click', (e) => {
                if (e.target === chk || e.target.classList.contains('fe-chk') || e.target.classList.contains('folder-chk') || e.target.closest('.fe-chk')) {
                    return;
                }
                if (e.target.closest('.th-chk')) {
                    if (chk) {
                        chk.checked = !chk.checked;
                        this.toggleItemSelection(pathKey, chk.checked, f, true);
                    }
                    return;
                }
                handleFolderNav();
            });

            if (chk) {
                chk.addEventListener('click', (e) => {
                    e.stopPropagation();
                });
                chk.addEventListener('change', (e) => {
                    e.stopPropagation();
                    if (isBlocked) {
                        chk.checked = false;
                        if (this.options.checkBlockedFolder) this.options.checkBlockedFolder(f, true);
                        return;
                    }
                    this.toggleItemSelection(pathKey, e.target.checked, f, true);
                });
            }

            this.elTableBody.appendChild(tr);
        });

        // 2. Render files
        sortedFiles.forEach(f => {
            const fileKey = this.getFileKey(f);
            const isSelected = this.selectedPaths.has(fileKey);
            const tr = document.createElement('tr');
            tr.className = `file-row${isSelected ? ' selected' : ''}`;

            const ext = (f.fileExtension || '').toLowerCase();
            const iconSvg = this.getFileIconSvg(ext);
            let copyBadgeHtml = '';

            if (this.options.getFileExtraDetails) {
                const extra = this.options.getFileExtraDetails(f);
                if (extra && extra.isCurrentlyCopying) {
                    copyBadgeHtml = '<span class="row-copy-badge in-queue">⏳ בהעתקה</span>';
                } else if (extra && extra.isCompleted) {
                    copyBadgeHtml = '<span class="row-copy-badge completed">✓ הועתק</span>';
                }
            }

            const formattedSize = f.formattedSize || this.formatBytes(f.sizeBytes);
            const formattedDate = f.lastModified ? this.formatDate(f.lastModified) : '--';
            const durationStr = f.duration || f.formattedDuration || '--';

            if (this.options.isKioskLayout) {
                tr.innerHTML = `
                    <td class="th-chk"><input type="checkbox" class="gold-checkbox item-chk file-chk fe-chk" data-path="${fileKey}" ${isSelected ? 'checked' : ''}></td>
                    <td><span class="file-name-container">${iconSvg} <strong style="margin-right: 6px;">${this.escapeHtml(f.fileName || f.name)}</strong>${copyBadgeHtml}</span></td>
                    <td style="text-align: center; font-variant-numeric: tabular-nums; color: var(--gold-highlight); font-family: monospace; font-size: 0.95rem;">${this.escapeHtml(durationStr)}</td>
                    <td>${this.escapeHtml(formattedSize)}</td>
                    <td style="direction: ltr; text-align: right;">${this.escapeHtml(formattedDate)}</td>
                `;
            } else {
                tr.innerHTML = `
                    ${this.options.allowMultiple ? `<td style="text-align:center;"><input type="checkbox" class="fe-chk fe-item-chk item-chk file-chk" data-path="${fileKey}" ${isSelected ? 'checked' : ''}></td>` : ''}
                    <td>🎵 ${this.escapeHtml(f.fileName || f.name)}</td>
                    <td><span class="fe-badge-type fe-badge-audio">קובץ שמע</span></td>
                    <td class="fe-col-duration">${this.escapeHtml(durationStr)}</td>
                    <td>${this.escapeHtml(formattedSize)}</td>
                    <td>${this.escapeHtml(formattedDate)}</td>
                `;
            }

            const chk = tr.querySelector('.file-chk, .fe-chk');

            tr.addEventListener('click', (e) => {
                if (e.target === chk || e.target.classList.contains('fe-chk') || e.target.classList.contains('file-chk') || e.target.closest('.fe-chk')) {
                    return;
                }
                if (!this.options.allowMultiple) {
                    this.selectedPaths.clear();
                    this.selectedPaths.add(fileKey);
                    this.renderTable();
                    this.updateSelectionSummary();
                } else {
                    const isSel = this.selectedPaths.has(fileKey);
                    if (chk) chk.checked = !isSel;
                    this.toggleItemSelection(fileKey, !isSel, f, false);
                }
            });

            if (chk) {
                chk.addEventListener('click', (e) => {
                    e.stopPropagation();
                });
                chk.addEventListener('change', (e) => {
                    e.stopPropagation();
                    this.toggleItemSelection(fileKey, e.target.checked, f, false);
                });
            }

            this.elTableBody.appendChild(tr);
        });

        this.updateSelectAllCheckbox();
    }

    getFileKey(file) {
        if (!file) return '';
        if (typeof file === 'string') return file.replace(/\\/g, '/').toLowerCase();
        const raw = file.fullPath || file.FullPath || file.relativePath || file.RelativePath || file.fileName || file.name || '';
        return raw.replace(/\\/g, '/').toLowerCase();
    }

    getFileIconSvg(ext) {
        const e = (ext || '').toLowerCase();
        if (e === '.mp4' || e === '.mkv' || e === '.avi') {
            return `<svg viewBox="0 0 24 24" width="20" height="20" fill="#8FA4BC"><path d="M18 4l2 4h-3l-2-4h-2l2 4h-3l-2-4H8l2 4H7L5 4H4c-1.1 0-1.99.9-1.99 2L2 18c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2V4h-4z"/></svg>`;
        }
        if (e === '.pdf') {
            return `<svg viewBox="0 0 24 24" width="20" height="20" fill="#f87171"><path d="M20 2H8c-1.1 0-2 .9-2 2v12c0 1.1.9 2 2 2h12c1.1 0 2-.9 2-2V4c0-1.1-.9-2-2-2zm-8.5 7.5c0 .83-.67 1.5-1.5 1.5H9v2H7.5V7H10c.83 0 1.5.67 1.5 1.5v1zm5 2c0 .83-.67 1.5-1.5 1.5h-2.5V7H15c.83 0 1.5.67 1.5 1.5v3zm4-3H19v1h1.5V11H19v2h-1.5V7h3v1.5z"/></svg>`;
        }
        return `<svg viewBox="0 0 24 24" width="20" height="20" fill="#C99A3E"><path d="M12 3v10.55c-.59-.34-1.27-.55-2-.55-2.21 0-4 1.79-4 4s1.79 4 4 4 4-1.79 4-4V7h4V3h-6z"/></svg>`;
    }

    navigateTo(newPath) {
        const normTarget = (newPath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');

        if (this.options.rootConstraint && normTarget) {
            const normRoot = this.options.rootConstraint.replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase();
            if (!normTarget.toLowerCase().startsWith(normRoot)) {
                return;
            }
        }

        this.selectedPaths.clear();
        this.currentPath = normTarget;

        if (this.elFilterInput) {
            this.elFilterInput.value = '';
        }
        if (this.elClearFilter) {
            this.elClearFilter.style.display = 'none';
        }
        this.filterText = '';

        return this.loadCurrentFolder();
    }

    navigateBack() {
        if (!this.currentPath) return;
        const parts = this.currentPath.split(/[\\/]/).filter(Boolean);
        parts.pop();
        const parentPath = parts.join('/');
        return this.navigateTo(parentPath);
    }

    toggleItemSelection(path, isSelected, itemObj = null, isFolder = false) {
        if (isSelected) {
            this.selectedPaths.add(path);
        } else {
            this.selectedPaths.delete(path);
        }
        this.renderTable();
        this.updateSelectionSummary();
    }

    toggleSelectAll(selectAll) {
        if (this.currentData.folders && (this.options.mode === 'folder' || this.options.mode === 'both')) {
            this.currentData.folders.forEach(f => {
                const pathKey = f.path || f.relativePath;
                const isBlocked = f.isProtected && this.options.checkBlockedFolder && this.options.checkBlockedFolder(f, false);
                if (isBlocked) return;

                if (selectAll) {
                    this.selectedPaths.add(pathKey);
                } else {
                    this.selectedPaths.delete(pathKey);
                }
            });
        }

        if (this.currentData.files && (this.options.mode === 'file' || this.options.mode === 'both')) {
            this.currentData.files.forEach(f => {
                const fileKey = this.getFileKey(f);
                if (selectAll) {
                    this.selectedPaths.add(fileKey);
                } else {
                    this.selectedPaths.delete(fileKey);
                }
            });
        }
        this.renderTable();
        this.updateSelectionSummary();
    }

    updateSelectAllCheckbox() {
        if (!this.elChkAll) return;
        const subFolders = (this.currentData.folders || []).filter(f => !(f.isProtected && this.options.checkBlockedFolder && this.options.checkBlockedFolder(f, false)));
        const files = this.currentData.files || [];
        const total = subFolders.length + files.length;
        if (total === 0) {
            this.elChkAll.checked = false;
            return;
        }

        const allFoldersSelected = subFolders.every(f => this.selectedPaths.has(f.path || f.relativePath));
        const allFilesSelected = files.every(f => this.selectedPaths.has(this.getFileKey(f)));
        this.elChkAll.checked = allFoldersSelected && allFilesSelected;
    }

    updateNavigationControls() {
        if (this.elTitle) {
            const folderName = this.getCurrentFolderName() || this.options.title || 'ראשי';
            this.elTitle.textContent = `תוכן התיקייה: ${folderName}`;
        }
        if (this.elBtnBack) {
            this.elBtnBack.disabled = !this.currentPath;
            this.elBtnBack.title = this.currentPath ? 'חזרה לתיקיית האב' : 'נמצא בתיקייה הראשית';
        }
    }

    updateSelectionSummary() {
        const count = this.selectedPaths.size;
        if (this.elSummary) {
            this.elSummary.textContent = `${count} פריטים נבחרו`;
        }

        this.updateSelectAllCheckbox();

        if (this.options.onSelectionChange) {
            const details = this.getSelectionDetails();
            this.options.onSelectionChange(details);
        }
    }

    getSelectionDetails() {
        const paths = Array.from(this.selectedPaths);
        const selectedFiles = [];
        const selectedFolders = [];
        let totalFiles = 0;
        let totalBytes = 0;

        paths.forEach(p => {
            const file = (this.currentData.files || []).find(f => this.getFileKey(f) === p || f.relativePath === p || f.fullPath === p);
            if (file) {
                selectedFiles.push(file);
                totalFiles++;
                totalBytes += (file.sizeBytes || file.SizeBytes || 0);
            } else {
                const folder = (this.currentData.folders || []).find(f => (f.path || f.relativePath) === p);
                if (folder) {
                    selectedFolders.push(folder);
                }
            }
        });

        paths.selectedFiles = selectedFiles;
        paths.selectedFolders = selectedFolders;
        paths.totalFiles = totalFiles;
        paths.totalBytes = totalBytes;

        return paths;
    }

    getCurrentFolderName() {
        if (!this.currentPath) return '';
        const parts = this.currentPath.split(/[\\/]/).filter(Boolean);
        return parts[parts.length - 1] || '';
    }

    formatBytes(bytes) {
        if (!bytes || bytes <= 0) return '0 B';
        const k = 1024;
        const sizes = ['B', 'KB', 'MB', 'GB'];
        const i = Math.floor(Math.log(bytes) / Math.log(k));
        return parseFloat((bytes / Math.pow(k, i)).toFixed(1)) + ' ' + sizes[i];
    }

    formatDate(dateStr) {
        if (!dateStr) return '--';
        try {
            const d = new Date(dateStr);
            if (isNaN(d.getTime())) return dateStr;
            return d.toLocaleDateString('he-IL', {
                day: '2-digit', month: '2-digit', year: 'numeric',
                hour: '2-digit', minute: '2-digit'
            });
        } catch {
            return dateStr;
        }
    }

    escapeHtml(str) {
        if (!str) return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    showPromptDialog(opts = {}) {
        return new Promise((resolve) => {
            const root = this.container ? this.container.querySelector('.file-explorer-root') : document.body;
            const backdrop = document.createElement('div');
            backdrop.className = 'fe-dialog-backdrop';

            const title = opts.title || '';
            const message = opts.message || '';
            const defaultValue = opts.defaultValue || '';
            const placeholder = opts.placeholder || '';
            const confirmText = opts.confirmText || 'אישור';
            const cancelText = opts.cancelText || 'ביטול';

            backdrop.innerHTML = `
                <div class="fe-dialog-box">
                    <h4 class="fe-dialog-title">${this.escapeHtml(title)}</h4>
                    ${message ? `<p class="fe-dialog-msg">${this.escapeHtml(message)}</p>` : ''}
                    <input type="text" class="fe-dialog-input" value="${this.escapeHtml(defaultValue)}" placeholder="${this.escapeHtml(placeholder)}">
                    <div class="fe-dialog-actions">
                        <button type="button" class="fe-dialog-btn-cancel">${this.escapeHtml(cancelText)}</button>
                        <button type="button" class="fe-dialog-btn-confirm">${this.escapeHtml(confirmText)}</button>
                    </div>
                </div>
            `;

            root.appendChild(backdrop);
            const input = backdrop.querySelector('.fe-dialog-input');
            const btnCancel = backdrop.querySelector('.fe-dialog-btn-cancel');
            const btnConfirm = backdrop.querySelector('.fe-dialog-btn-confirm');

            if (window.OnScreenKeyboard) {
                window.OnScreenKeyboard.attach(input, { layout: 'he' });
            }

            input.focus();
            input.select();

            const close = (val) => {
                if (backdrop.parentNode) {
                    backdrop.parentNode.removeChild(backdrop);
                }
                resolve(val);
            };

            btnCancel.onclick = () => close(null);
            btnConfirm.onclick = () => close(input.value.trim());

            input.onkeydown = (e) => {
                if (e.key === 'Enter') {
                    e.preventDefault();
                    close(input.value.trim());
                } else if (e.key === 'Escape') {
                    close(null);
                }
            };
        });
    }

    showConfirmDialog(opts = {}) {
        return new Promise((resolve) => {
            const root = this.container ? this.container.querySelector('.file-explorer-root') : document.body;
            const backdrop = document.createElement('div');
            backdrop.className = 'fe-dialog-backdrop';

            const title = opts.title || '';
            const message = opts.message || '';
            const confirmText = opts.confirmText || 'אישור';
            const cancelText = opts.cancelText || 'ביטול';
            const isDangerous = opts.isDangerous === true;

            backdrop.innerHTML = `
                <div class="fe-dialog-box">
                    <h4 class="fe-dialog-title">${this.escapeHtml(title)}</h4>
                    <p class="fe-dialog-msg ${isDangerous ? 'fe-danger-msg' : ''}">${this.escapeHtml(message)}</p>
                    <div class="fe-dialog-actions">
                        <button type="button" class="fe-dialog-btn-cancel">${this.escapeHtml(cancelText)}</button>
                        <button type="button" class="fe-dialog-btn-confirm ${isDangerous ? 'fe-danger-btn' : ''}">${this.escapeHtml(confirmText)}</button>
                    </div>
                </div>
            `;

            root.appendChild(backdrop);
            const btnCancel = backdrop.querySelector('.fe-dialog-btn-cancel');
            const btnConfirm = backdrop.querySelector('.fe-dialog-btn-confirm');

            const close = (confirmed) => {
                if (backdrop.parentNode) {
                    backdrop.parentNode.removeChild(backdrop);
                }
                resolve(confirmed);
            };

            btnCancel.onclick = () => close(false);
            btnConfirm.onclick = () => close(true);
        });
    }

    async promptCreateFolder() {
        const folderName = await this.showPromptDialog({
            title: 'יצירת תיקייה חדשה',
            message: 'הזן שם עבור התיקייה החדשה:',
            confirmText: 'צור תיקייה'
        });
        if (!folderName) return;

        try {
            await window.bridge.send('createFolder', {
                parentPath: this.currentPath,
                folderName: folderName,
                allowedUsbRoot: this.options.allowedUsbRoot
            });
            await this.loadCurrentFolder();
        } catch (err) {
            if (window.showDialog) window.showDialog('שגיאה ביצירת תיקייה: ' + (err.message || err));
        }
    }

    async promptRename() {
        const selected = Array.from(this.selectedPaths);
        if (selected.length !== 1) {
            if (window.showDialog) window.showDialog('יש לבחור פריט אחד בלבד לשינוי שם.');
            return;
        }

        const targetPath = selected[0];
        const oldName = targetPath.split(/[\\/]/).pop();
        const newName = await this.showPromptDialog({
            title: 'שינוי שם',
            message: `שינוי שם עבור '${oldName}':`,
            defaultValue: oldName,
            confirmText: 'שנה שם'
        });
        if (!newName || newName === oldName) return;

        try {
            await window.bridge.send('renameEntry', {
                targetPath,
                newName: newName,
                allowedUsbRoot: this.options.allowedUsbRoot
            });
            this.selectedPaths.delete(targetPath);
            await this.loadCurrentFolder();
        } catch (err) {
            if (window.showDialog) window.showDialog('שגיאה בשינוי שם: ' + (err.message || err));
        }
    }

    async promptDelete() {
        const selected = Array.from(this.selectedPaths);
        if (selected.length === 0) {
            if (window.showDialog) window.showDialog('לא נבחרו פריטים למחיקה.');
            return;
        }

        const countText = selected.length === 1 ? 'הפריט הנבחר' : `${selected.length} פריטים נבחרים`;
        const conf = await this.showConfirmDialog({
            title: 'מחיקת פריטים',
            message: `האם אתה בטוח שברצונך למחוק לצמיתות את ${countText}? פעולה זו אינה ניתנת לביטול!`,
            confirmText: 'מחק לצמיתות',
            isDangerous: true
        });
        if (!conf) return;

        try {
            for (const targetPath of selected) {
                await window.bridge.send('deleteEntry', {
                    targetPath,
                    allowedUsbRoot: this.options.allowedUsbRoot
                });
                this.selectedPaths.delete(targetPath);
            }
            await this.loadCurrentFolder();
        } catch (err) {
            if (window.showDialog) window.showDialog('שגיאה במחיקה: ' + (err.message || err));
        }
    }

    getSelectedPaths() {
        return Array.from(this.selectedPaths);
    }
}

/**
 * Static Factory for FileExplorerComponent
 */
const FileExplorerComponent = {
    mount(containerElement, options = {}) {
        return new FileExplorerInstance(containerElement, options);
    },

    attach(elements, options = {}) {
        return new FileExplorerInstance(elements, Object.assign({}, options, { isAttached: true }));
    },

    open(options = {}) {
        return new Promise((resolve) => {
            const overlay = document.createElement('div');
            overlay.className = 'fe-modal-overlay';

            const win = document.createElement('div');
            win.className = 'fe-modal-window';
            overlay.appendChild(win);
            document.body.appendChild(overlay);

            const mergedOptions = Object.assign({}, options, {
                showSidebarTree: options.showSidebarTree !== false
            });

            const explorer = new FileExplorerInstance(win, mergedOptions);

            const close = (result) => {
                if (window.OnScreenKeyboard) {
                    window.OnScreenKeyboard.close();
                }
                document.body.removeChild(overlay);
                resolve(result);
            };

            explorer.elBtnCancel.addEventListener('click', () => {
                close({ cancelled: true, paths: [] });
            });

            explorer.elBtnConfirm.addEventListener('click', () => {
                let paths = explorer.getSelectedPaths();
                if (paths.length === 0 && options.mode === 'folder') {
                    paths = [explorer.currentPath];
                }
                close({ cancelled: false, paths });
            });
        });
    }
};

window.FileExplorerComponent = FileExplorerComponent;
