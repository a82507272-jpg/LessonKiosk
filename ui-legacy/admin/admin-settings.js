// ==========================================================================
// ADMIN SETTINGS & LOGS - Configuration, System Announcements & Logs
// ==========================================================================

function updateRootBadge(path) {
    const badge = document.getElementById('admin-current-root-badge');
    if (badge) {
        if (path) {
            badge.textContent = `שורש: ${path}`;
            badge.title = path;
        } else {
            badge.textContent = 'שורש: ברירת מחדל';
        }
    }
}

async function loadSettings() {
    try {
        const cfg = await bridge.send('getConfig');
        if (cfg) {
            state.appConfig = cfg;
            const studioName = document.getElementById('cfg-studio-name');
            if (studioName) studioName.value = cfg.studioName || '';
            const idlePrompt = document.getElementById('cfg-idle-prompt');
            if (idlePrompt) idlePrompt.value = cfg.idlePromptText || '';
            const rootInput = document.getElementById('cfg-lessons-root');
            if (rootInput) {
                rootInput.value = cfg.lessonsRootPath || '';
            }
            updateRootBadge(cfg.lessonsRootPath);

            // מדיניות תיקיות מוגנות בקיוסק
            const isBlocked = !!(cfg.blockProtectedFoldersAccess ?? cfg.BlockProtectedFoldersAccess);
            const radioBlocked = document.getElementById('mode-protected-blocked');
            const radioPin = document.getElementById('mode-protected-pin');
            if (radioBlocked && radioPin) {
                if (isBlocked) {
                    radioBlocked.checked = true;
                } else {
                    radioPin.checked = true;
                }
            }
            const blockedMsgInput = document.getElementById('cfg-blocked-message');
            if (blockedMsgInput) {
                blockedMsgInput.value = cfg.protectedFoldersBlockedMessage ?? cfg.ProtectedFoldersBlockedMessage ?? 'תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.';
            }

            // הודעת מערכת במסך הפתיחה
            populateAnnouncementSettings(cfg);
        }
    } catch (e) {
        console.error('טעינת הגדרות נכשלה:', e);
    }
}

async function loadLogs() {
    const tbody = document.getElementById('admin-logs-tbody');
    const cat = document.getElementById('log-filter-cat')?.value || null;
    if (!tbody) return;
    tbody.innerHTML = '<tr><td colspan="5" class="text-center text-muted">טוען יומן...</td></tr>';

    try {
        const logs = await bridge.send('getLogs', { category: cat, limit: 100 });
        tbody.innerHTML = '';
        if (!logs || logs.length === 0) {
            tbody.innerHTML = '<tr><td colspan="5" class="text-center text-muted">אין רשומות ביומן.</td></tr>';
            return;
        }

        logs.forEach(l => {
            const tr = document.createElement('tr');
            const d = new Date(l.timestamp).toLocaleString('he-IL', {
                day: '2-digit', month: '2-digit', year: 'numeric',
                hour: '2-digit', minute: '2-digit', second: '2-digit'
            });
            tr.innerHTML = `
                <td style="direction: ltr; text-align: right;">${d}</td>
                <td><span class="badge badge-blue">${l.category}</span></td>
                <td>${l.severity === 2 ? '⚠️ שגיאה' : 'מידע'}</td>
                <td><strong>${l.action}</strong></td>
                <td>${l.message}</td>
            `;
            tbody.appendChild(tr);
        });
    } catch (e) {
        tbody.innerHTML = `<tr><td colspan="5" class="text-center text-danger">שגיאה: ${e.message}</td></tr>`;
    }
}

function populateAnnouncementSettings(cfg) {
    if (!cfg) return;

    const chkEnabled = document.getElementById('cfg-announcement-enabled');
    const inputTitle = document.getElementById('cfg-announcement-title');
    const inputContent = document.getElementById('cfg-announcement-content');
    const lblFileName = document.getElementById('lbl-announcement-filename');
    const btnClearFile = document.getElementById('btn-clear-announcement-file');
    const chkAutoScroll = document.getElementById('cfg-announcement-autoscroll');
    const inputSpeed = document.getElementById('cfg-announcement-speed');

    const isEnabled = (cfg.idleAnnouncementEnabled ?? cfg.IdleAnnouncementEnabled) === true;
    const title = cfg.idleAnnouncementTitle ?? cfg.IdleAnnouncementTitle ?? 'הודעת מערכת';
    const type = cfg.idleAnnouncementType ?? cfg.IdleAnnouncementType ?? 'none';
    const content = cfg.idleAnnouncementContent ?? cfg.IdleAnnouncementContent ?? '';
    const fileName = cfg.idleAnnouncementFileName ?? cfg.IdleAnnouncementFileName ?? '';
    const autoScroll = (cfg.idleAnnouncementAutoScroll ?? cfg.IdleAnnouncementAutoScroll) !== false;
    const speed = cfg.idleAnnouncementScrollSpeed ?? cfg.IdleAnnouncementScrollSpeed ?? 25;

    state.announcementType = type;
    state.announcementFileName = fileName;

    if (chkEnabled) chkEnabled.checked = isEnabled;
    if (inputTitle) inputTitle.value = title;
    if (inputContent) inputContent.value = content;
    if (chkAutoScroll) chkAutoScroll.checked = autoScroll;
    if (inputSpeed) inputSpeed.value = speed;

    if (lblFileName) {
        lblFileName.textContent = fileName ? fileName : 'לא נבחר קובץ';
    }
    if (btnClearFile) {
        btnClearFile.style.display = fileName || content ? 'inline-block' : 'none';
    }

    updateAnnouncementPreview();
}

function updateAnnouncementPreview() {
    const inputContent = document.getElementById('cfg-announcement-content');
    const previewBody = document.getElementById('preview-announcement-body');

    if (!previewBody) return;

    const content = (inputContent?.value || '').trim();

    if (!content) {
        previewBody.innerHTML = '<span class="text-muted">אין תוכן להצגה</span>';
        return;
    }

    if (state.announcementType === 'image' || content.startsWith('data:image/')) {
        previewBody.innerHTML = `<div><img src="${content}" style="width:100%; height:auto; display:block; border-radius:4px;" alt="תצוגה מקדימה"></div>`;
    } else {
        previewBody.innerHTML = content;
    }
}

function setupSettingsAndLogsEvents() {
    // Update Master Admin Password (PBKDF2)
    const btnSaveAdminPwd = document.getElementById('btn-save-admin-password');
    if (btnSaveAdminPwd) {
        btnSaveAdminPwd.onclick = async () => {
            const newPwd = document.getElementById('admin-new-password-input').value.trim();
            if (!newPwd) {
                await showDialog({ title: 'סיסמה חדשה', message: 'אנא הזן סיסמה חדשה.', type: 'warning' });
                return;
            }

            try {
                await bridge.send('changeAdminPassword', { newPassword: newPwd });
                await showDialog({ title: 'עדכון סיסמה', message: 'סיסמת מנהל עודכנה בהצלחה (מגובבת ב-PBKDF2)!', type: 'success' });
                document.getElementById('admin-new-password-input').value = '';
            } catch (e) {
                await showDialog({ title: 'שגיאה בעדכון סיסמה', message: `שגיאה בעדכון סיסמה: ${e.message}`, type: 'error' });
            }
        };
    }

    // Update Unified Content & Requests PIN (PBKDF2)
    const btnSaveContentPin = document.getElementById('btn-save-content-pin');
    if (btnSaveContentPin) {
        btnSaveContentPin.onclick = async () => {
            const newPin = document.getElementById('content-pin-input').value.trim();
            if (!newPin) {
                await showDialog({ title: 'קוד גישה חדש', message: 'אנא הזן קוד גישה חדש.', type: 'warning' });
                return;
            }

            try {
                await bridge.send('changeContentPassword', { newPassword: newPin });
                await showDialog({ title: 'עדכון קוד גישה', message: 'קוד הגישה לשיעורים ובקשות עודכן בהצלחה!', type: 'success' });
                document.getElementById('content-pin-input').value = '';
            } catch (e) {
                await showDialog({ title: 'שגיאה בעדכון קוד גישה', message: `שגיאה בעדכון קוד גישה: ${e.message}`, type: 'error' });
            }
        };
    }

    // Save Protected Folders Policy
    const btnSaveProtectedPolicy = document.getElementById('btn-save-protected-policy');
    if (btnSaveProtectedPolicy) {
        btnSaveProtectedPolicy.onclick = async () => {
            const radioBlocked = document.getElementById('mode-protected-blocked');
            const isBlocked = radioBlocked ? radioBlocked.checked : false;
            const blockedMsgInput = document.getElementById('cfg-blocked-message');
            const blockedMsg = blockedMsgInput ? blockedMsgInput.value.trim() : '';

            try {
                const currentCfg = state.appConfig || {};
                const finalMsg = blockedMsg || currentCfg.protectedFoldersBlockedMessage || currentCfg.ProtectedFoldersBlockedMessage || 'תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.';
                const updatedCfg = Object.assign({}, currentCfg, {
                    blockProtectedFoldersAccess: isBlocked,
                    BlockProtectedFoldersAccess: isBlocked,
                    protectedFoldersBlockedMessage: finalMsg,
                    ProtectedFoldersBlockedMessage: finalMsg
                });

                await bridge.send('updateConfig', updatedCfg);
                state.appConfig = updatedCfg;
                await showDialog({ title: 'מדיניות אבטחה', message: 'מדיניות התיקיות המוגנות נשמרה בהצלחה!', type: 'success' });
            } catch (e) {
                await showDialog({ title: 'שגיאה במדיניות אבטחה', message: `שגיאה בשמירת מדיניות אבטחה: ${e.message}`, type: 'error' });
            }
        };
    }

    // Save Branding Settings
    const btnSaveBranding = document.getElementById('btn-save-branding');
    if (btnSaveBranding) {
        btnSaveBranding.onclick = async () => {
            const studioName = document.getElementById('cfg-studio-name').value.trim();
            const idlePrompt = document.getElementById('cfg-idle-prompt').value.trim();
            const radioBlocked = document.getElementById('mode-protected-blocked');
            const isBlocked = radioBlocked ? radioBlocked.checked : false;
            const blockedMsgInput = document.getElementById('cfg-blocked-message');
            const blockedMsg = blockedMsgInput ? blockedMsgInput.value.trim() : '';

            try {
                const currentCfg = state.appConfig || {};
                const finalMsg = blockedMsg || currentCfg.protectedFoldersBlockedMessage || currentCfg.ProtectedFoldersBlockedMessage || 'תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.';
                const updatedCfg = Object.assign({}, currentCfg, {
                    studioName: studioName || currentCfg.studioName,
                    idlePromptText: idlePrompt || currentCfg.idlePromptText,
                    blockProtectedFoldersAccess: isBlocked,
                    BlockProtectedFoldersAccess: isBlocked,
                    protectedFoldersBlockedMessage: finalMsg,
                    ProtectedFoldersBlockedMessage: finalMsg
                });

                await bridge.send('updateConfig', updatedCfg);
                state.appConfig = updatedCfg;
                await showDialog({ title: 'הגדרות מיתוג', message: 'הגדרות המיתוג נשמרו בהצלחה!', type: 'success' });
            } catch (e) {
                await showDialog({ title: 'שגיאה בהגדרות מיתוג', message: `שגיאה בשמירת הגדרות: ${e.message}`, type: 'error' });
            }
        };
    }

    // System Announcement Handlers (Idle Screen)
    const btnPickAnnouncementFile = document.getElementById('btn-pick-announcement-file');
    const btnClearAnnouncementFile = document.getElementById('btn-clear-announcement-file');
    const btnSaveAnnouncement = document.getElementById('btn-save-announcement');
    const inputAnnTitle = document.getElementById('cfg-announcement-title');
    const inputAnnContent = document.getElementById('cfg-announcement-content');

    if (inputAnnTitle) {
        inputAnnTitle.addEventListener('input', updateAnnouncementPreview);
    }
    if (inputAnnContent) {
        inputAnnContent.addEventListener('input', () => {
            if (!state.announcementType || state.announcementType === 'none') {
                state.announcementType = 'html';
            }
            updateAnnouncementPreview();
        });
    }

    if (btnPickAnnouncementFile) {
        btnPickAnnouncementFile.onclick = async () => {
            try {
                const res = await bridge.send('pickAnnouncementFile');
                if (res && res.success) {
                    state.announcementType = res.fileType || 'text';
                    state.announcementFileName = res.fileName || '';
                    const lblFile = document.getElementById('lbl-announcement-filename');
                    if (lblFile) {
                        lblFile.textContent = res.fileName;
                        lblFile.title = res.filePath || res.fileName;
                    }
                    if (inputAnnContent) {
                        inputAnnContent.value = res.content || '';
                    }
                    if (btnClearAnnouncementFile) {
                        btnClearAnnouncementFile.style.display = 'inline-block';
                    }
                    if (inputAnnTitle && !inputAnnTitle.value.trim()) {
                        inputAnnTitle.value = res.fileName.replace(/\.[^/.]+$/, '');
                    }
                    updateAnnouncementPreview();
                } else if (res && res.error) {
                    await showDialog({ title: 'בחירת קובץ', message: res.error, type: 'error' });
                }
            } catch (err) {
                await showDialog({ title: 'שגיאה בבחירת קובץ', message: `שגיאה בבחירת קובץ: ${err.message}`, type: 'error' });
            }
        };
    }

    if (btnClearAnnouncementFile) {
        btnClearAnnouncementFile.onclick = () => {
            state.announcementType = 'none';
            state.announcementFileName = '';
            const lblFile = document.getElementById('lbl-announcement-filename');
            if (lblFile) {
                lblFile.textContent = 'לא נבחר קובץ';
                lblFile.title = '';
            }
            if (inputAnnContent) {
                inputAnnContent.value = '';
            }
            btnClearAnnouncementFile.style.display = 'none';
            updateAnnouncementPreview();
        };
    }

    if (btnSaveAnnouncement) {
        btnSaveAnnouncement.onclick = async () => {
            const chkEnabled = document.getElementById('cfg-announcement-enabled');
            const isEnabled = chkEnabled ? chkEnabled.checked : false;
            const title = (inputAnnTitle?.value || '').trim() || 'הודעת מערכת';
            const content = (inputAnnContent?.value || '').trim();
            const chkAutoScroll = document.getElementById('cfg-announcement-autoscroll');
            const autoScroll = chkAutoScroll ? chkAutoScroll.checked : true;
            const inputSpeed = document.getElementById('cfg-announcement-speed');
            const speed = parseInt(inputSpeed?.value, 10) || 25;

            let finalType = state.announcementType;
            if (!finalType || finalType === 'none') {
                if (content.startsWith('data:image/')) {
                    finalType = 'image';
                } else if (content) {
                    finalType = 'html';
                } else {
                    finalType = 'none';
                }
            }

            try {
                const currentCfg = state.appConfig || {};
                const updatedCfg = Object.assign({}, currentCfg, {
                    idleAnnouncementEnabled: isEnabled,
                    IdleAnnouncementEnabled: isEnabled,
                    idleAnnouncementTitle: title,
                    IdleAnnouncementTitle: title,
                    idleAnnouncementType: finalType,
                    IdleAnnouncementType: finalType,
                    idleAnnouncementContent: content,
                    IdleAnnouncementContent: content,
                    idleAnnouncementFileName: state.announcementFileName || '',
                    IdleAnnouncementFileName: state.announcementFileName || '',
                    idleAnnouncementAutoScroll: autoScroll,
                    IdleAnnouncementAutoScroll: autoScroll,
                    idleAnnouncementScrollSpeed: speed,
                    IdleAnnouncementScrollSpeed: speed
                });

                await bridge.send('updateConfig', updatedCfg);
                state.appConfig = updatedCfg;
                await showDialog({ title: 'הודעת מערכת', message: 'הודעת המערכת נשמרה בהצלחה!', type: 'success' });
            } catch (err) {
                await showDialog({ title: 'שגיאה בהודעת מערכת', message: `שגיאה בשמירת הודעת מערכת: ${err.message}`, type: 'error' });
            }
        };
    }

    // Logs filter change
    const filterCat = document.getElementById('log-filter-cat');
    if (filterCat) filterCat.onchange = loadLogs;

    // Browse Lessons Root Button
    const btnBrowseLessonsRoot = document.getElementById('btn-browse-lessons-root');
    if (btnBrowseLessonsRoot) {
        btnBrowseLessonsRoot.onclick = async () => {
            const currentInput = document.getElementById('cfg-lessons-root');
            const initialPath = currentInput ? currentInput.value.trim() : '';
            try {
                const res = await bridge.send('pickFolder', { initialPath });
                if (res && res.selectedPath) {
                    if (currentInput) {
                        currentInput.value = res.selectedPath;
                    }
                }
            } catch (e) {
                await showDialog({ title: 'בחירת תיקייה', message: `שגיאה בבחירת תיקייה: ${e.message}`, type: 'error' });
            }
        };
    }

    // Save Lessons Root Button
    const btnSaveLessonsRoot = document.getElementById('btn-save-lessons-root');
    if (btnSaveLessonsRoot) {
        btnSaveLessonsRoot.onclick = async () => {
            const input = document.getElementById('cfg-lessons-root');
            const newPath = input ? input.value.trim() : '';
            if (!newPath) {
                await showDialog({ title: 'נתיב תיקייה', message: 'אנא הזן או בחר נתיב תיקייה חוקי.', type: 'warning' });
                return;
            }

            const confirmMsg = `האם אתה בטוח שברצונך לשנות את ספריית השיעורים הראשית ל:\n"${newPath}"?\n\nשים לב: למשתמשי העמדה תהיה גישה אך ורק לתיקייה זו. הגדרות סיסמה של תיקיות במיקום החדש יותאמו, והפניות לתיקיות שאינן קיימות עוד יימחקו אוטומטית.`;
            const confirmed = await showConfirm({
                title: 'שינוי ספריית שיעורים ראשית',
                message: confirmMsg,
                confirmText: 'שנה ספרייה ראשית',
                cancelText: 'ביטול',
                isDestructive: true
            });
            if (!confirmed) {
                return;
            }

            try {
                const res = await bridge.send('setLessonsRoot', { newPath });
                if (res && res.success) {
                    updateRootBadge(res.newRoot);
                    if (state.appConfig) {
                        state.appConfig.lessonsRootPath = res.newRoot;
                    }
                    await showDialog({
                        title: 'עדכון ספריית שיעורים',
                        message: `ספריית השיעורים עודכנה בהצלחה!\n\nנתיב חדש: ${res.newRoot}\nהגדרות סיסמה שנשמרו: ${res.passwordsPreserved}\nהגדרות סיסמה שהותאמו: ${res.passwordsRemapped}\nהגדרות סיסמה שהוסרו (לא רלוונטיות): ${res.passwordsRemoved}`,
                        type: 'success'
                    });

                    // רענון עץ התיקיות בסייר המנהל
                    state.folderTree = null;
                    if (state.adminExplorer) {
                        await state.adminExplorer.loadCurrentFolder();
                    }
                }
            } catch (e) {
                await showDialog({ title: 'שגיאה בעדכון ספריית שיעורים', message: `שגיאה בעדכון ספריית השיעורים: ${e.message}`, type: 'error' });
            }
        };
    }
}
