// ==========================================================================
// KIOSK CONTROLLER - Matching Reference Images 1 & 2
// ==========================================================================

const state = {
    connectedDrives: [],
    currentView: 'idle',
    folderTree: null,
    currentPath: '',
    currentFolderNode: null,
    selectedFiles: new Map(), // fullPath -> { sourcePath, relativeDestinationPath, sizeBytes, folderPath, folderPassword }
    selectedFolders: new Map(), // relativePath -> node
    folderPasswords: new Map(), // relativePath -> pin
    supervisorPin: null, // Unified supervisor PIN for all protected folders
    isPromptingFolderPassword: false,
    activeJobId: null,
    isCopying: false,
    copyCompleted: false,
    isProgressModalMinimized: false,
    activeCopyFilePaths: new Set(),
    completedCopyFilePaths: new Set(),
    lastCompletedJobSummary: null,
    pendingProtectedFolder: null,
    sortField: 'name',
    sortAsc: true,
    filterText: '',
    announcementConfig: null,
    announcementAnimId: null,
    announcementPaused: false,
    currentCopyDestFolder: null,
    currentCopyDestLabel: null
};

function getPasswordForFolder(folderPath) {
    if (state.supervisorPin) return state.supervisorPin;
    if (folderPath === undefined || folderPath === null) return state.folderPasswords.get('') || null;
    let curr = folderPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
    while (curr) {
        if (state.folderPasswords.has(curr)) {
            return state.folderPasswords.get(curr);
        }
        const idx = curr.lastIndexOf('/');
        if (idx === -1) break;
        curr = curr.substring(0, idx);
    }
    return state.folderPasswords.get('') || null;
}

function isFolderUnlocked(folderPath) {
    return !!getPasswordForFolder(folderPath);
}

function escapeHtml(str) {
    if (str === null || str === undefined) return '';
    return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');
}

function getFileSelectionKey(fileOrPath) {
    if (!fileOrPath) return '';
    if (typeof fileOrPath === 'string') {
        return fileOrPath.replace(/\\/g, '/').toLowerCase();
    }
    const raw = fileOrPath.fullPath || fileOrPath.FullPath || fileOrPath.sourcePath || fileOrPath.relativePath || fileOrPath.RelativePath || fileOrPath.fileName || fileOrPath.name || '';
    return raw.replace(/\\/g, '/').toLowerCase();
}

// DOM Elements
const views = {
    idle: document.getElementById('view-idle'),
    main: document.getElementById('view-main'),
    copy: document.getElementById('view-copy'),
    request: document.getElementById('view-request')
};

const elCurrentFolderTitle = document.getElementById('current-folder-title');
const elBreadcrumbs = document.getElementById('folder-breadcrumbs');
const elFilesTbody = document.getElementById('files-table-body');
const elSelectAllChk = document.getElementById('chk-select-all-files');
const elSelFilesCount = document.getElementById('sel-files-count');
const elSelFilesSize = document.getElementById('sel-files-size');
const elSelFilesSpace = document.getElementById('sel-files-space');
const elBtnStartCopy = document.getElementById('btn-start-copy');
const elBtnStartCopyText = document.getElementById('btn-start-copy-text');
const elTargetDriveSelect = document.getElementById('target-drive-select');

// Live Footer Elements
const elStatClock = document.getElementById('stat-live-clock');
const elStatDate = document.getElementById('stat-live-date');
const elStatDisk = document.getElementById('stat-disk-free');

const modalCopyProg = document.getElementById('modal-copy-progress');

// Floating Copy Progress Widget Elements
const elFloatingCopyWidget = document.getElementById('floating-copy-widget');
const elFcwTitle = document.getElementById('fcw-title');
const elFcwPct = document.getElementById('fcw-pct');
const elFcwSub = document.getElementById('fcw-sub');
const elFcwFill = document.getElementById('fcw-fill');
const elFcwBtnExpand = document.getElementById('fcw-btn-expand');
const elBtnContinueSelection = document.getElementById('btn-continue-selection');
const elBtnMinimizeCopy = document.getElementById('btn-minimize-copy');

// Initialization
async function initKiosk() {
    try {
        initStatusBar(elStatClock, elStatDate);
    } catch (e) {
        console.error('initStatusBar error:', e);
    }

    try {
        setupBridgeSubscriptions();
    } catch (e) {
        console.error('setupBridgeSubscriptions error:', e);
    }

    try {
        setupEventListeners();
    } catch (e) {
        console.error('setupEventListeners error:', e);
    }

    try {
        if (typeof initKioskExplorer === 'function') {
            initKioskExplorer();
        }
    } catch (e) {
        console.error('initKioskExplorer error:', e);
    }

    try {
        await loadInitialConfig();
    } catch (e) {
        console.error('loadInitialConfig error:', e);
    }

    try {
        await refreshUsbDrives();
    } catch (e) {
        console.error('refreshUsbDrives error:', e);
    }

    try {
        initInactivityTracker();
    } catch (e) {
        console.error('initInactivityTracker error:', e);
    }

    // בדיקות חוזרות קצרות לוודא תפיסת כונן במקרה של השהיית אתחול ב-WebView2/Backend
    setTimeout(() => { refreshUsbDrives(); }, 600);
    setTimeout(() => { refreshUsbDrives(); }, 1800);
}

if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initKiosk);
} else {
    initKiosk();
}

// ==========================================================================
// Inactivity Tracker (Auto-reset for public kiosk between users)
// ==========================================================================
const INACTIVITY_TIMEOUT_MS = 100 * 1000; // 100 שניות עד להצגת אזהרת אי-פעילות
const INACTIVITY_COUNTDOWN_SECONDS = 20;  // 20 שניות ספירה לאחור (סה"כ 120 שניות)

let inactivityTimer = null;
let inactivityCountdownInterval = null;
let inactivityRemainingSeconds = INACTIVITY_COUNTDOWN_SECONDS;

function hideInactivityWarning() {
    if (inactivityCountdownInterval) {
        clearInterval(inactivityCountdownInterval);
        inactivityCountdownInterval = null;
    }
    const modalInactivity = document.getElementById('modal-inactivity-warning');
    if (modalInactivity) {
        modalInactivity.classList.remove('active');
    }
}

function resetInactivityTimer() {
    hideInactivityWarning();
    if (inactivityTimer) {
        clearTimeout(inactivityTimer);
    }
    inactivityTimer = setTimeout(showInactivityCountdown, INACTIVITY_TIMEOUT_MS);
}

function showInactivityCountdown() {
    // בעת העתקה פעילה לא מפריעים
    if (state.isCopying) {
        resetInactivityTimer();
        return;
    }

    // אם המשתמש כבר במסך פתיחה (idle) ואין כוננים מחוברים, אין צורך באזהרה
    const hasDrives = state.connectedDrives && state.connectedDrives.length > 0;
    if (!hasDrives && state.currentView === 'idle') {
        resetInactivityTimer();
        return;
    }

    const modalInactivity = document.getElementById('modal-inactivity-warning');
    const elNum = document.getElementById('inactivity-countdown-num');
    const elText = document.getElementById('inactivity-seconds-text');

    inactivityRemainingSeconds = INACTIVITY_COUNTDOWN_SECONDS;
    if (elNum) elNum.textContent = inactivityRemainingSeconds;
    if (elText) elText.textContent = `${inactivityRemainingSeconds} שניות`;

    if (modalInactivity) {
        modalInactivity.classList.add('active');
    }

    if (inactivityCountdownInterval) {
        clearInterval(inactivityCountdownInterval);
    }

    inactivityCountdownInterval = setInterval(() => {
        inactivityRemainingSeconds--;
        if (elNum) elNum.textContent = inactivityRemainingSeconds;
        if (elText) elText.textContent = `${inactivityRemainingSeconds} שניות`;

        if (inactivityRemainingSeconds <= 0) {
            clearInterval(inactivityCountdownInterval);
            inactivityCountdownInterval = null;
            handleInactivityTimeout();
        }
    }, 1000);
}

function handleInactivityTimeout() {
    hideInactivityWarning();

    // בעת העתקה פעילה או חלון התקדמות לא מפריעים
    if (state.isCopying) {
        resetInactivityTimer();
        return;
    }

    if (window.OnScreenKeyboard) {
        window.OnScreenKeyboard.close();
    }

    const modalBlocked = document.getElementById('modal-protected-blocked-notice');
    if (modalBlocked) modalBlocked.classList.remove('active');
    const modalChoice = document.getElementById('modal-copy-choice');
    if (modalChoice) modalChoice.classList.remove('active');

    // איפוס וסגירת חיפוש
    const searchInput = document.getElementById('main-search-input');
    if (searchInput) searchInput.value = '';
    const searchPanel = document.getElementById('main-search-results-panel');
    if (searchPanel) searchPanel.style.display = 'none';
    const clearBtn = document.getElementById('btn-clear-main-search');
    if (clearBtn) clearBtn.style.display = 'none';

    const hasDrives = state.connectedDrives && state.connectedDrives.length > 0;
    if (hasDrives) {
        if (state.currentView !== 'main') {
            switchView('main');
        }
    } else {
        if (state.currentView !== 'idle') {
            switchView('idle');
        }
    }

    resetInactivityTimer();
}

function initInactivityTracker() {
    const activityEvents = ['pointerdown', 'keydown', 'touchstart', 'mousemove', 'wheel', 'click', 'input'];
    activityEvents.forEach(evt => {
        window.addEventListener(evt, resetInactivityTimer, { passive: true });
    });

    const btnContinue = document.getElementById('btn-inactivity-continue');
    if (btnContinue) {
        btnContinue.addEventListener('click', (e) => {
            e.stopPropagation();
            resetInactivityTimer();
        });
    }

    resetInactivityTimer();
}

// ==========================================================================
// Screen State Reset Functions (Between Users & Screen Exits)
// ==========================================================================
function resetCopyScreenState() {
    // 1. איפוס כל הקבצים והתיקיות שנבחרו
    state.selectedFiles.clear();
    state.selectedFolders.clear();

    // 2. איפוס עמודת מיון וכיוון מיון לברירת מחדל (לפי שם עולה)
    state.sortField = 'name';
    state.sortAsc = true;
    updateSortHeaders();

    // 3. איפוס סינון מקומי בתיקייה
    state.filterText = '';
    const filterInput = document.getElementById('kiosk-filter-input');
    if (filterInput) filterInput.value = '';
    const clearFilterBtn = document.getElementById('btn-clear-kiosk-filter');
    if (clearFilterBtn) clearFilterBtn.style.display = 'none';

    // 4. איפוס ניווט תיקיות
    state.currentPath = '';
    state.currentFolderNode = null;

    // 5. איפוס גלילה
    const filesContainer = document.querySelector('.files-table-container');
    if (filesContainer) filesContainer.scrollTop = 0;

    // 6. איפוס אלמנטי ממשק
    if (elSelectAllChk) elSelectAllChk.checked = false;
    if (elCurrentFolderTitle) elCurrentFolderTitle.textContent = 'תוכן התיקייה: שיעורים';
    if (elBreadcrumbs) {
        elBreadcrumbs.innerHTML = '<span class="crumb crumb-active">שיעורים</span>';
        const rootCrumb = elBreadcrumbs.querySelector('.crumb');
        if (rootCrumb) rootCrumb.onclick = () => navigateToFolder('');
    }
    state.currentCopyDestFolder = null;
    state.currentCopyDestLabel = null;

    // 7. אבטחה בין משתמשים: נעילת תיקיות מוגנות שנפתחו בסשן
    state.folderPasswords.clear();
    state.supervisorPin = null;

    // 8. עדכון מוני בחירה בתחתית ומצב כפתור חזרה שלב
    updateSelectionSummary();
    const btnBackFolder = document.getElementById('btn-back-folder');
    if (btnBackFolder) {
        btnBackFolder.disabled = true;
        btnBackFolder.title = 'נמצא בתיקייה הראשית';
    }

    // 9. איפוס מלא של מעקב העתקות, תגיות והווידג'ט הצף
    state.completedCopyFilePaths.clear();
    state.activeCopyFilePaths.clear();
    state.isCopying = false;
    state.copyCompleted = false;
    state.activeJobId = null;
    state.isProgressModalMinimized = false;
    state.lastCompletedJobSummary = null;
    if (elFloatingCopyWidget) elFloatingCopyWidget.style.display = 'none';
    closeCopyProgressModal();
}

function resetMainSearchState() {
    const searchInput = document.getElementById('main-search-input');
    if (searchInput) searchInput.value = '';
    const searchPanel = document.getElementById('main-search-results-panel');
    if (searchPanel) searchPanel.style.display = 'none';
    const clearBtn = document.getElementById('btn-clear-main-search');
    if (clearBtn) clearBtn.style.display = 'none';
}

function resetRequestFormState() {
    const reqForm = document.getElementById('kiosk-request-form');
    if (reqForm) reqForm.reset();
}

// View Routing & Badges
async function switchView(viewName, targetFolder = null) {
    if (window.OnScreenKeyboard) {
        window.OnScreenKeyboard.close();
    }
    const prevView = state.currentView;
    state.currentView = viewName;

    Object.keys(views).forEach(v => {
        if (v === viewName) {
            views[v].classList.add('active');
        } else {
            views[v].classList.remove('active');
        }
    });

    if (viewName === 'idle') {
        startAnnouncementTicker();
    } else {
        stopAnnouncementTicker();
    }

    // איפוס מלא של מסך ההעתקה בעת יציאה ממנו
    if (prevView === 'copy' && viewName !== 'copy') {
        resetCopyScreenState();
    }

    if (viewName === 'main' || viewName === 'idle') {
        resetMainSearchState();
        resetRequestFormState();
    }

    if (viewName === 'idle') {
        resetCopyScreenState();
    }

    if (viewName === 'copy') {
        const destFolder = targetFolder !== null ? targetFolder : '';
        if (targetFolder === null) {
            // כניסה חדשה ממסך ראשי - איפוס מלא למצב נקי
            resetCopyScreenState();
        }
        await loadInitialConfig();
        await loadFolderTree(destFolder);
    }
}

function isProtectedFoldersBlocked() {
    return !!(state.appConfig?.blockProtectedFoldersAccess ?? state.appConfig?.BlockProtectedFoldersAccess);
}

function showProtectedFolderBlockedNotice(folderName) {
    const modal = document.getElementById('modal-protected-blocked-notice');
    if (!modal) return;

    const titleEl = document.getElementById('blocked-notice-title');
    const msgEl = document.getElementById('blocked-notice-message');
    const closeBtn = document.getElementById('btn-close-blocked-notice');

    if (titleEl) {
        titleEl.textContent = folderName ? `תיקייה מוגנת: ${folderName}` : 'תיקייה מוגנת';
    }

    const defaultMsg = 'תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.';
    const customMsg = state.appConfig?.protectedFoldersBlockedMessage ?? state.appConfig?.ProtectedFoldersBlockedMessage ?? defaultMsg;
    if (msgEl) {
        msgEl.textContent = customMsg;
    }

    modal.classList.add('active');

    const handleClose = () => {
        modal.classList.remove('active');
        if (closeBtn) closeBtn.removeEventListener('click', handleClose);
    };
    if (closeBtn) {
        closeBtn.addEventListener('click', handleClose, { once: true });
    }
}

async function loadInitialConfig() {
    try {
        const config = await bridge.send('getConfig');
        if (config) {
            state.appConfig = config;
            applyConfigToTheme(config);
        }
    } catch (e) {
        console.error('טעינת תצורה נכשלה:', e);
    }
}

function applyConfigToTheme(config) {
    if (!config) return;

    if (config.studioName) {
        document.title = config.studioName;
    }

    if (config.idlePromptText) {
        const elPrompt = document.getElementById('idle-prompt-display');
        if (elPrompt) elPrompt.textContent = config.idlePromptText;
    }

    if (config.copyButtonText) {
        const elCopyTitle = document.querySelector('#card-action-copy .card-title-gold');
        if (elCopyTitle) elCopyTitle.textContent = config.copyButtonText;
    }

    if (config.requestButtonText) {
        const elReqTitle = document.querySelector('#card-action-request .card-title-gold');
        if (elReqTitle) elReqTitle.textContent = config.requestButtonText;
    }

    // טיפול בלוגו התוכנה בכל המסכים (ראשי, המתנה, ניווט) עם גיבוי מלא
    const defaultLogo = '../shared/assets/crest.png';
    let resolvedLogo = defaultLogo;

    if (config.logoPath && typeof config.logoPath === 'string' && config.logoPath.trim() !== '') {
        const trimmed = config.logoPath.trim();
        if (trimmed === 'assets/logo.svg' || trimmed === 'assets/crest.png') {
            resolvedLogo = '../shared/' + trimmed;
        } else if (trimmed === '../shared/assets/logo.svg' || trimmed === '../shared/assets/crest.png') {
            resolvedLogo = trimmed;
        } else {
            resolvedLogo = trimmed;
        }
    }

    document.querySelectorAll('.crest-large-img, .crest-compact-img, .crest-nav-img').forEach(img => {
        img.onerror = function () {
            if (this.src !== defaultLogo) {
                this.src = defaultLogo;
            }
        };
        img.src = resolvedLogo;
    });

    const root = document.documentElement;
    if (config.primaryColor) {
        root.style.setProperty('--gold-primary', config.primaryColor);
        root.style.setProperty('--gold-bright', config.primaryColor);
    }
    if (config.backgroundColor) {
        root.style.setProperty('--bg-base', config.backgroundColor);
    }
    if (config.textColor) {
        root.style.setProperty('--text-primary', config.textColor);
    }
    if (config.backgroundImagePath) {
        document.body.style.backgroundImage = `url('${config.backgroundImagePath}')`;
        document.body.style.backgroundSize = 'cover';
        document.body.style.backgroundPosition = 'center';
    }
    if (config.enableAnimations === false) {
        root.style.setProperty('--transition-fast', 'none');
    }

    // רנדור הודעת מערכת במסך הפתיחה
    renderIdleAnnouncement(config);
}

// USB Drives Detection
async function refreshUsbDrives() {
    try {
        const drives = await bridge.send('getConnectedDrives');
        handleDrivesUpdated(drives || []);
    } catch (e) {
        console.error('שגיאה בשליפת כוננים:', e);
    }
}

function handleDrivesUpdated(drives) {
    const list = Array.isArray(drives) ? drives : [];
    state.connectedDrives = list;

    // עדכון כונן יעד ב-Footer: כמות המקום הפנוי תוצג אך ורק כשמחובר אונקי
    if (list.length > 0) {
        const first = list[0];
        const bytes = first.availableFreeSpaceBytes || first.totalFreeSpaceBytes || 0;
        const freeGb = (bytes / (1024 * 1024 * 1024)).toFixed(0);
        if (elStatDisk) elStatDisk.textContent = `כונן USB: ${freeGb} GB פנויים (${first.driveLetter})`;
    } else {
        if (elStatDisk) elStatDisk.textContent = `כונן USB: לא מחובר`;
    }

    updateDriveDropdown(list);

    if (list.length === 0) {
        hideInactivityWarning();
        // כשאין כונן - עוברים למסך פתיחה (Image 1 Top)
        switchView('idle');
        state.folderPasswords.clear();
        state.supervisorPin = null;
        state.selectedFiles.clear();
        state.selectedFolders.clear();
        updateSelectionSummary();

        // איפוס חיפוש ראשי
        const searchInput = document.getElementById('main-search-input');
        if (searchInput) searchInput.value = '';
        const searchPanel = document.getElementById('main-search-results-panel');
        if (searchPanel) searchPanel.style.display = 'none';
        const clearBtn = document.getElementById('btn-clear-main-search');
        if (clearBtn) clearBtn.style.display = 'none';
    } else {
        // כשמחובר כונן והיינו ב-idle - עוברים למסך ראשי (Image 1 Bottom)
        if (state.currentView === 'idle') {
            switchView('main');
        }
    }
}

function updateDriveDropdown(drives) {
    if (!elTargetDriveSelect) return;
    const currentVal = elTargetDriveSelect.value;
    elTargetDriveSelect.innerHTML = '';
    drives.forEach(d => {
        const opt = document.createElement('option');
        opt.value = d.driveLetter;
        let text = d.displayName || '';
        if (d.totalSizeBytes && text && !text.includes('מתוך') && !text.includes('סה"כ')) {
            const freeBytes = d.availableFreeSpaceBytes || d.totalFreeSpaceBytes || 0;
            const freeGb = (freeBytes / (1024 * 1024 * 1024)).toFixed(1);
            const totalGb = (d.totalSizeBytes / (1024 * 1024 * 1024)).toFixed(1);
            const label = (d.volumeLabel && d.volumeLabel.trim()) ? d.volumeLabel.trim() : 'כונן USB';
            const letter = (d.driveLetter || '').replace(/[/\\]+$/, '');
            text = `${label} (${letter}) - ${freeGb} GB פנוי מתוך ${totalGb} GB`;
        }
        opt.textContent = text || d.displayName;
        elTargetDriveSelect.appendChild(opt);
    });
    if (currentVal && drives.some(d => d.driveLetter === currentVal)) {
        elTargetDriveSelect.value = currentVal;
    }
}

function setupBridgeSubscriptions() {
    bridge.on('drivesChanged', (drives) => handleDrivesUpdated(drives));
    bridge.on('usbConnected', () => refreshUsbDrives());
    bridge.on('usbDisconnected', () => refreshUsbDrives());

    bridge.on('folderTreeChanged', async () => {
        if (!state.isCopying) {
            state.folderTree = null;
            if (state.currentView === 'copy') {
                await loadFolderTree();
            }
        }
    });

    bridge.on('copyProgress', (p) => updateCopyProgress(p));
    bridge.on('copyJobCompleted', async (job) => {
        state.isCopying = false;
        state.copyCompleted = true;
        state.activeJobId = null;

        // העברת כל הקבצים שהיו בהעתקה לרשימת המועתקים ואיפוס רשימת ההעתקה הפעילה
        state.activeCopyFilePaths.forEach(p => state.completedCopyFilePaths.add(p));
        state.activeCopyFilePaths.clear();

        const status = (job?.status || job?.Status || 'Completed').toString();
        const statusLower = status.toLowerCase();
        const filesCompleted = job?.filesCompleted ?? job?.FilesCompleted ?? 0;
        const filesFailed = job?.filesFailed ?? job?.FilesFailed ?? 0;
        const totalFiles = job?.totalFiles ?? job?.TotalFiles ?? 0;
        const destLabel = state.currentCopyDestLabel || 'שיעורים שהועתקו';

        state.lastCompletedJobSummary = {
            status,
            statusLower,
            filesCompleted,
            filesFailed,
            totalFiles,
            destLabel,
            errorMessage: job?.errorMessage || job?.ErrorMessage || ''
        };

        // אם המודל היה ממוזער והמשתמש המשיך בבחירת שיעורים במסך ההעתקה:
        if (state.isProgressModalMinimized && state.currentView === 'copy') {
            closeCopyProgressModal();

            if (elFcwTitle) elFcwTitle.textContent = 'ההעתקה הושלמה ✓';
            if (elFcwPct) elFcwPct.textContent = '100%';
            if (elFcwFill) elFcwFill.style.width = '100%';
            if (elFcwSub) elFcwSub.textContent = `${filesCompleted} קבצים הועתקו ל-USB`;

            setTimeout(() => {
                if (!state.isCopying && elFloatingCopyWidget) {
                    elFloatingCopyWidget.style.display = 'none';
                }
            }, 6000);

            updateSelectionSummary();
            renderFilesTable(state.currentFolderNode);

            if (statusLower === 'cancelled') {
                showToast('העתקת הקבצים בוטלה ע"י המשתמש.');
            } else if (statusLower === 'faulted' || (filesCompleted === 0 && totalFiles > 0)) {
                showToast(`⚠️ העתקת הקבצים נכשלה: ${job?.errorMessage || job?.ErrorMessage || 'שגיאה בהעתקה'}`);
            } else if (statusLower === 'completedwitherrors' || filesFailed > 0) {
                showToast(`⚠️ ההעתקה הושלמה עם שגיאות: ${filesCompleted} הצליחו, ${filesFailed} נכשלו.`);
            } else {
                showToast(`✅ ההעתקה הושלמה בהצלחה! (${filesCompleted} קבצים הועתקו ל-USB)`);
            }
            return;
        }

        // Set progress bar to 100%
        const fillEl = document.getElementById('prog-fill');
        const pctEl = document.getElementById('prog-pct');
        const speedEl = document.getElementById('prog-speed');
        if (fillEl) fillEl.style.width = '100%';
        if (pctEl) pctEl.textContent = '100%';
        if (speedEl) speedEl.textContent = 'הסתיים';

        // Brief delay (300ms) so the user actually sees 100% before modal closes
        await new Promise(res => setTimeout(res, 300));
        closeCopyProgressModal();

        state.selectedFiles.clear();
        state.selectedFolders.clear();
        updateSelectionSummary();
        renderFilesTable(state.currentFolderNode);

        await showCopyCompletionDialog(state.lastCompletedJobSummary);
    });

    bridge.on('adminSecretComboTriggered', () => openAdminModal());
    bridge.on('devInternalDrivesToggled', (data) => {
        const isEnabled = data && data.enabled;
        showDevToast(isEnabled ? '⚡ מצב פיתוח: זיהוי כוננים פנימיים כחיצוניים הופעל' : '🔌 מצב פיתוח: זיהוי כוננים פנימיים בוטל');
    });
}

function showDevToast(text) {
    let toast = document.getElementById('dev-mode-toast');
    if (!toast) {
        toast = document.createElement('div');
        toast.id = 'dev-mode-toast';
        toast.style.position = 'fixed';
        toast.style.top = '22px';
        toast.style.left = '50%';
        toast.style.transform = 'translateX(-50%) translateY(0)';
        toast.style.backgroundColor = '#111925';
        toast.style.color = '#F1E6C8';
        toast.style.border = '1px solid #6F5225';
        toast.style.padding = '12px 28px';
        toast.style.borderRadius = '30px';
        toast.style.fontSize = '1.05rem';
        toast.style.fontWeight = '600';
        toast.style.boxShadow = '0 10px 30px rgba(3, 6, 10, 0.7), 0 0 14px rgba(201, 154, 62, 0.14)';
        toast.style.zIndex = '999999';
        toast.style.pointerEvents = 'none';
        toast.style.transition = 'opacity 0.3s ease, transform 0.3s ease';
        document.body.appendChild(toast);
    }
    toast.textContent = text;
    toast.style.opacity = '1';
    toast.style.transform = 'translateX(-50%) translateY(0)';
    clearTimeout(toast._timeout);
    toast._timeout = setTimeout(() => {
        toast.style.opacity = '0';
        toast.style.transform = 'translateX(-50%) translateY(-12px)';
    }, 3200);
}

// Admin Modal
async function openAdminModal() {
    const pin = await PinPadModal.open({
        title: 'כניסת מנהל מערכת',
        subtitle: 'הזן קוד מנהל למעבר לממשק הניהול',
        submitText: 'כניסה לניהול'
    });
    if (!pin) return;

    try {
        const res = await bridge.send('loginAdmin', { password: pin });
        if (res && res.success) {
            window.location.href = '../admin/index.html';
        } else {
            await showDialog({ title: 'כניסת מנהל', message: 'קוד מנהל שגוי!', type: 'error' });
        }
    } catch (e) {
        await showDialog({ title: 'שגיאה', message: `שגיאה: ${e.message}`, type: 'error' });
    }
}

// Wire-up Event Listeners
function setupEventListeners() {
    // קיצור מקשים למצב פיתוח: Ctrl + Shift + D או Ctrl + Alt + D
    window.addEventListener('keydown', async (e) => {
        if (e.ctrlKey && (e.shiftKey || e.altKey) && (e.key === 'd' || e.key === 'D' || e.key === 'ג')) {
            e.preventDefault();
            try {
                const res = await bridge.send('devToggleInternalDrives');
                if (res && res.success) {
                    showDevToast(res.enabled ? '⚡ מצב פיתוח: זיהוי כוננים פנימיים כחיצוניים הופעל' : '🔌 מצב פיתוח: זיהוי כוננים פנימיים בוטל');
                }
            } catch (err) {
                // במצב שאינו dev או אם פקודה לא קיימת
            }
        }
    });

    // Recalculate announcement ticker when window size or orientation changes
    let announcementResizeTimer = null;
    window.addEventListener('resize', () => {
        clearTimeout(announcementResizeTimer);
        announcementResizeTimer = setTimeout(() => {
            if (state.currentView === 'idle' && state.announcementConfig) {
                setupAnnouncementTicker();
            }
        }, 150);
    });

    // Navigation cards
    document.getElementById('card-action-copy').onclick = () => switchView('copy');
    document.getElementById('card-action-request').onclick = async () => {
        const pin = await PinPadModal.open({
            title: 'בקשת הוספת שיעור - אימות קוד אחראי',
            subtitle: 'הזן קוד אחראי לפתיחת טופס הבקשה',
            submitText: 'אישור כניסה'
        });
        if (!pin) return;

        try {
            const res = await bridge.send('verifyContentPassword', { password: pin });
            if (res && res.isValid) {
                switchView('request');
            } else {
                await showDialog({ title: 'גישה מוגבלת', message: 'קוד אחראי שגוי! הגישה למסך בקשת שיעור מוגבלת למורשים.', type: 'error' });
            }
        } catch (e) {
            await showDialog({ title: 'שגיאה', message: `שגיאה באימות קוד אחראי: ${e.message}`, type: 'error' });
        }
    };
    const btnBackToMain = document.getElementById('btn-back-to-main');
    if (btnBackToMain) {
        btnBackToMain.onclick = () => switchView('main');
    }

    const btnBackFolder = document.getElementById('btn-back-folder');
    if (btnBackFolder) {
        btnBackFolder.onclick = async () => {
            if (state.currentPath) {
                const lastSlash = state.currentPath.lastIndexOf('/');
                const parentPath = lastSlash >= 0 ? state.currentPath.substring(0, lastSlash) : '';
                await navigateToFolder(parentPath);
            }
        };
    }
    document.getElementById('btn-request-back').onclick = () => switchView('main');

    // Start Copy
    elBtnStartCopy.onclick = handleStartCopy;

    // Cancel Copy
    document.getElementById('btn-cancel-copy').onclick = async () => {
        state.isCopying = false;
        state.copyCompleted = true;
        state.activeCopyFilePaths.clear();
        if (elFloatingCopyWidget) elFloatingCopyWidget.style.display = 'none';
        closeCopyProgressModal();
        if (state.activeJobId) {
            try {
                await bridge.send('cancelCopy', { jobId: state.activeJobId });
            } catch (err) {
                // Ignore cancel errors
            }
        }
        updateSelectionSummary();
        renderFilesTable(state.currentFolderNode);
    };

    // Continue Selection / Minimize Modal
    const minimizeCopyModal = () => {
        state.isProgressModalMinimized = true;
        closeCopyProgressModal();
        if (elFloatingCopyWidget && state.isCopying && !state.copyCompleted) {
            elFloatingCopyWidget.style.display = 'flex';
        }
        updateSelectionSummary();
        renderFilesTable(state.currentFolderNode);
    };

    if (elBtnContinueSelection) {
        elBtnContinueSelection.onclick = minimizeCopyModal;
    }
    if (elBtnMinimizeCopy) {
        elBtnMinimizeCopy.onclick = minimizeCopyModal;
    }

    // Expand floating copy widget to full modal or show completion details
    if (elFloatingCopyWidget) {
        const handleWidgetExpand = async () => {
            if (state.copyCompleted || !state.isCopying) {
                elFloatingCopyWidget.style.display = 'none';
                if (state.lastCompletedJobSummary) {
                    await showCopyCompletionDialog(state.lastCompletedJobSummary);
                }
                return;
            }
            state.isProgressModalMinimized = false;
            elFloatingCopyWidget.style.display = 'none';
            openCopyProgressModal();
        };

        elFloatingCopyWidget.onclick = handleWidgetExpand;
        if (elFcwBtnExpand) {
            elFcwBtnExpand.onclick = (e) => {
                e.stopPropagation();
                handleWidgetExpand();
            };
        }
    }

    // Secret Admin Area Trigger (top-left)
    document.getElementById('admin-secret-trigger').ondblclick = openAdminModal;

    // Global keyboard shortcuts for admin mode:
    // Ctrl + Alt + Shift + X (official secret combo) or Ctrl + Shift + A (developer friendly)
    document.addEventListener('keydown', (e) => {
        const isOfficialCombo = e.ctrlKey && e.altKey && e.shiftKey && (e.key === 'X' || e.key === 'x' || e.code === 'KeyX');
        const isEasyCombo = e.ctrlKey && e.shiftKey && (e.key === 'A' || e.key === 'a' || e.code === 'KeyA');
        if (isOfficialCombo || isEasyCombo) {
            e.preventDefault();
            openAdminModal();
        }
    });
    document.getElementById('kiosk-request-form').onsubmit = async (e) => {
        e.preventDefault();
        const src = document.getElementById('req-file-path').value.trim();
        let lessonName = document.getElementById('req-lesson-name')?.value?.trim() || '';
        if (!lessonName && src) {
            const fileName = src.split(/[\\/]/).pop() || '';
            lessonName = fileName.replace(/\.[^/.]+$/, '');
        }
        const name = document.getElementById('req-student-name').value.trim();
        const target = document.getElementById('req-target-folder').value;
        const note = document.getElementById('req-note').value.trim();

        try {
            await bridge.send('submitRequest', {
                sourceFilePath: src,
                lessonName: lessonName,
                studentName: name,
                requestedTargetFolderPath: target,
                note: note
            });
            await showDialog({ title: 'הגשת בקשה', message: 'בקשתך הוגשה בהצלחה ותמתין לאישור המנהל.', type: 'success' });
            document.getElementById('kiosk-request-form').reset();
            switchView('main');
        } catch (err) {
            await showDialog({ title: 'שגיאה בהגשת בקשה', message: `שגיאה בהגשת הבקשה:\n${err.message}`, type: 'error' });
        }
    };

    // כפתור ארגון כונן USB לפני ההעתקה
    const btnOrganizeUsb = document.getElementById('btn-organize-usb');
    if (btnOrganizeUsb) {
        btnOrganizeUsb.onclick = async () => {
            let driveLetter = elTargetDriveSelect?.value || (state.connectedDrives[0]?.driveLetter ?? '');
            if (!driveLetter && state.appConfig?.isDevMode) {
                driveLetter = 'C:\\';
            }
            if (!driveLetter) {
                await showDialog({ title: 'כונן USB', message: 'אנא חבר כונן USB תחילה.', type: 'warning' });
                return;
            }

            try {
                const res = await bridge.send('resolveUsbDestination', { driveLetter });
                if (res && res.destinationPath) {
                    await window.FileExplorerComponent.open({
                        mode: 'both',
                        rootConstraint: res.destinationPath,
                        allowedUsbRoot: res.destinationPath,
                        managementActions: { createFolder: true, rename: true, delete: true },
                        title: 'ארגון שיעורים ב-USB (' + res.destinationPath + ')',
                        confirmText: 'סגור'
                    });
                }
            } catch (err) {
                await showDialog({ title: 'סייר USB', message: 'שגיאה בפתיחת סייר ה-USB: ' + err.message, type: 'error' });
            }
        };
    }

    // כפתור בחירת קובץ שמע מה-USB בטופס הבקשה
    const btnBrowseReqFile = document.getElementById('btn-browse-req-file');
    if (btnBrowseReqFile) {
        btnBrowseReqFile.onclick = async () => {
            let driveLetter = elTargetDriveSelect?.value || (state.connectedDrives[0]?.driveLetter ?? '');
            if (!driveLetter && state.appConfig?.isDevMode) {
                driveLetter = 'C:\\';
            }
            if (!driveLetter) {
                await showDialog({ title: 'כונן USB', message: 'אנא חבר כונן USB המכיל את קובץ השיעור.', type: 'warning' });
                return;
            }
            const res = await window.FileExplorerComponent.open({
                mode: 'file',
                startPath: driveLetter,
                allowedUsbRoot: driveLetter,
                allowedExtensions: ['.mp3', '.wav', '.m4a', '.flac', '.aac'],
                title: 'בחר קובץ שמע מתוך כונן ה-USB',
                confirmText: 'בחר קובץ זה'
            });
            if (!res.cancelled && res.paths.length > 0) {
                const selectedFile = res.paths[0];
                document.getElementById('req-file-path').value = selectedFile;
                const lessonNameInput = document.getElementById('req-lesson-name');
                if (lessonNameInput && !lessonNameInput.value.trim()) {
                    const fileName = selectedFile.split(/[\\/]/).pop() || '';
                    lessonNameInput.value = fileName.replace(/\.[^/.]+$/, '');
                }
            }
        };

        const reqFilePathInput = document.getElementById('req-file-path');
        const reqLessonNameInput = document.getElementById('req-lesson-name');
        if (reqFilePathInput && reqLessonNameInput) {
            reqFilePathInput.addEventListener('change', () => {
                if (!reqLessonNameInput.value.trim() && reqFilePathInput.value.trim()) {
                    const fileName = reqFilePathInput.value.trim().split(/[\\/]/).pop() || '';
                    reqLessonNameInput.value = fileName.replace(/\.[^/.]+$/, '');
                }
            });
        }
    }

    // כפתור בחירת תיקיית יעד בעץ השיעורים בטופס הבקשה
    const btnBrowseReqFolder = document.getElementById('btn-browse-req-folder');
    if (btnBrowseReqFolder) {
        btnBrowseReqFolder.onclick = async () => {
            const res = await window.FileExplorerComponent.open({
                mode: 'folder',
                title: 'בחר תיקיית יעד בעץ השיעורים',
                confirmText: 'בחר תיקייה זו'
            });
            if (!res.cancelled && res.paths.length > 0) {
                document.getElementById('req-target-folder').value = res.paths[0];
            }
        };
    }

    // חיבור מקלדת המסך לכל שדות הקלט
    if (window.OnScreenKeyboard) {
        const reqFile = document.getElementById('req-file-path');
        const reqLesson = document.getElementById('req-lesson-name');
        const reqName = document.getElementById('req-student-name');
        const reqFolder = document.getElementById('req-target-folder');
        const reqNote = document.getElementById('req-note');

        if (reqFile) window.OnScreenKeyboard.attach(reqFile, { layout: 'en' });
        if (reqLesson) window.OnScreenKeyboard.attach(reqLesson, { layout: 'he' });
        if (reqName) window.OnScreenKeyboard.attach(reqName, { layout: 'he' });
        if (reqFolder) window.OnScreenKeyboard.attach(reqFolder, { layout: 'he' });
        if (reqNote) window.OnScreenKeyboard.attach(reqNote, { layout: 'he' });

        const folderPwdInput = document.getElementById('folder-password-input');
        const adminPwdInput = document.getElementById('admin-password-input');
        const kioskFilter = document.getElementById('kiosk-filter-input');
        if (folderPwdInput) window.OnScreenKeyboard.attach(folderPwdInput, { layout: 'numeric' });
        if (adminPwdInput) window.OnScreenKeyboard.attach(adminPwdInput, { layout: 'numeric' });
        if (kioskFilter) window.OnScreenKeyboard.attach(kioskFilter, { layout: 'he' });
    }

    // הפעלת סרגל חיפוש במסך הראשי
    initMainScreenSearch();
}
