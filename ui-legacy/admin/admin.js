// ==========================================================================
// ADMIN CONTROLLER - Navigation, State, Dashboard & Subscriptions
// ==========================================================================

const state = {
    connectedDrives: [],
    pendingRequests: [],
    folderTree: null,
    selectedFolder: '',
    selectedFiles: new Set(),
    appConfig: null,
    activeAudioReq: null,
    isPlayingAudio: false,
    audioPlaybackSpeedIndex: 0,
    audioPlaybackSpeeds: [1.0, 1.25, 1.5, 1.75, 2.0],
    isScrubbing: false,
    announcementType: 'none',
    announcementFileName: '',
    adminExplorer: null
};

function escapeHtml(str) {
    if (str === null || str === undefined) return '';
    return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');
}

// DOM Elements
const navItems = document.querySelectorAll('.nav-item-lux');
const panes = document.querySelectorAll('.admin-pane');
const elBadgeReq = document.getElementById('nav-badge-requests');

// Dashboard Elements
const elKpiUsb = document.getElementById('kpi-usb-count');
const elKpiFiles = document.getElementById('kpi-total-files');
const elKpiPending = document.getElementById('kpi-pending-count');
const elKpiDisk = document.getElementById('kpi-disk-free');
const elRecentTbody = document.getElementById('dashboard-recent-tbody');

// Requests Elements
const elAdminReqTbody = document.getElementById('admin-requests-tbody');
const elReqPlayerDock = document.getElementById('req-audio-player-bar');
const elReqAudio = document.getElementById('req-native-audio');
const elReqPlayerSoundwave = document.getElementById('req-player-soundwave');
const elReqPlayerTitle = document.getElementById('req-player-title');
const elReqPlayerSubtitle = document.getElementById('req-player-subtitle');
const elBtnPlayerToggle = document.getElementById('btn-player-toggle');
const elBtnPlayerSkipBack = document.getElementById('btn-player-skip-back');
const elBtnPlayerSkipForward = document.getElementById('btn-player-skip-forward');
const elReqPlayerCurrentTime = document.getElementById('req-player-current-time');
const elReqPlayerDuration = document.getElementById('req-player-duration');
const elReqPlayerScrubber = document.getElementById('req-player-scrubber');
const elBtnPlayerSpeed = document.getElementById('btn-player-speed');
const elBtnPlayerMute = document.getElementById('btn-player-mute');
const elReqPlayerVolume = document.getElementById('req-player-volume');
const elBtnPlayerApprove = document.getElementById('btn-player-approve');
const elBtnPlayerReject = document.getElementById('btn-player-reject');
const elBtnPlayerClose = document.getElementById('btn-player-close');

// Upload Elements
const elUploadTargetFolder = document.getElementById('admin-up-target-folder');
const elUploadFileInput = document.getElementById('file-upload-input');
const elDragDropTarget = document.getElementById('drag-drop-target');

// Folder Password Modal Elements
const modalSetPwd = document.getElementById('modal-set-folder-pwd');
const inputFolderNewPwd = document.getElementById('admin-folder-new-pwd');

// Footer Elements
const elClock = document.getElementById('admin-stat-clock');
const elDate = document.getElementById('admin-stat-date');
const elAdminDisk = document.getElementById('admin-stat-disk-free');

function updateAdminDrives(drives) {
    const list = Array.isArray(drives) ? drives : [];
    state.connectedDrives = list;

    if (elKpiUsb) {
        elKpiUsb.textContent = list.length;
    }

    if (elKpiDisk) {
        if (list.length > 0) {
            const first = list[0];
            const bytes = first.availableFreeSpaceBytes || first.totalFreeSpaceBytes || 0;
            const freeGb = (bytes / (1024 * 1024 * 1024)).toFixed(0);
            elKpiDisk.textContent = `${freeGb} GB פנוי (${first.driveLetter})`;
        } else {
            elKpiDisk.textContent = 'ממתין ל-USB';
        }
    }

    if (elAdminDisk) {
        if (list.length > 0) {
            const first = list[0];
            const bytes = first.availableFreeSpaceBytes || first.totalFreeSpaceBytes || 0;
            const freeGb = (bytes / (1024 * 1024 * 1024)).toFixed(0);
            elAdminDisk.textContent = `דיסק: ${freeGb} GB פנויים (${first.driveLetter})`;
        } else {
            elAdminDisk.textContent = 'דיסק: 0 GB פנויים';
        }
    }
}

// --------------------------------------------------------------------------
// Navigation
// --------------------------------------------------------------------------
function setupNavigation() {
    navItems.forEach(item => {
        item.addEventListener('click', () => {
            const paneId = item.getAttribute('data-pane');
            switchPane(paneId);
        });
    });

    const activeItem = document.querySelector('.nav-item-lux.active');
    if (activeItem) {
        switchPane(activeItem.getAttribute('data-pane'));
    }
}

function switchPane(paneId) {
    if (window.OnScreenKeyboard) {
        window.OnScreenKeyboard.close();
    }

    navItems.forEach(btn => {
        if (btn.getAttribute('data-pane') === paneId) {
            btn.classList.add('active');
        } else {
            btn.classList.remove('active');
        }
    });

    panes.forEach(pane => {
        if (pane.id === paneId) {
            pane.classList.add('active');
        } else {
            pane.classList.remove('active');
        }
    });

    if (paneId !== 'pane-requests') {
        stopAndCloseAudioPlayer();
    }

    if (paneId === 'pane-dashboard') {
        refreshDashboard();
    } else if (paneId === 'pane-folders') {
        initAdminFolderExplorer();
    } else if (paneId === 'pane-requests') {
        loadPendingRequests();
    } else if (paneId === 'pane-upload') {
        populateUploadFolders();
    } else if (paneId === 'pane-settings') {
        loadSettings();
    } else if (paneId === 'pane-logs') {
        loadLogs();
    }
}

// --------------------------------------------------------------------------
// Dashboard
// --------------------------------------------------------------------------
async function refreshDashboard() {
    try {
        const drives = await bridge.send('getConnectedDrives');
        updateAdminDrives(drives || []);
    } catch (e) {
        console.error('getConnectedDrives error:', e);
    }

    try {
        const tree = await bridge.send('getFolderTree');
        state.folderTree = tree;
        const totalFiles = countTreeItems(tree);
        if (elKpiFiles) elKpiFiles.textContent = totalFiles;
    } catch (e) {
        console.error('getFolderTree error:', e);
    }

    try {
        const requests = await bridge.send('getPendingRequests');
        state.pendingRequests = requests || [];
        if (elKpiPending) elKpiPending.textContent = state.pendingRequests.length;
        if (elBadgeReq) elBadgeReq.textContent = state.pendingRequests.length;
        renderRecentRequestsTable(state.pendingRequests.slice(0, 5));
    } catch (e) {
        console.error('getPendingRequests error:', e);
    }

    try {
        const cfg = await bridge.send('getConfig');
        if (cfg) {
            state.appConfig = cfg;
            updateRootBadge(cfg.lessonsRootPath);
        }
    } catch (e) {
        console.error('getConfig error:', e);
    }
}

function countTreeItems(root) {
    if (!root) return 0;
    let count = (root.files ? root.files.length : (root.fileCount || 0));
    (root.subFolders || []).forEach(sub => {
        count += countTreeItems(sub);
    });
    return count;
}

function renderRecentRequestsTable(requests) {
    if (!elRecentTbody) return;
    elRecentTbody.innerHTML = '';

    if (!requests || requests.length === 0) {
        elRecentTbody.innerHTML = '<tr><td colspan="5" class="text-center text-muted" style="padding: 24px;">אין בקשות ממתינות.</td></tr>';
        return;
    }

    const recent = requests.slice(0, 5);
    recent.forEach(req => {
        const tr = document.createElement('tr');
        const d = new Date(req.submittedAt).toLocaleDateString('he-IL', {
            day: '2-digit', month: '2-digit', year: 'numeric'
        });
        const lessonTitle = req.lessonName || req.originalFileName || '';

        tr.innerHTML = `
            <td style="direction: ltr; text-align: right;">${d}</td>
            <td>${escapeHtml(req.requestedTargetFolderPath || '(כללי)')}</td>
            <td><strong>${escapeHtml(req.studentName)}</strong></td>
            <td>${escapeHtml(lessonTitle)}</td>
            <td>${escapeHtml(req.notes || '')}</td>
        `;

        elRecentTbody.appendChild(tr);
    });
}

// --------------------------------------------------------------------------
// Event Listeners
// --------------------------------------------------------------------------
function setupEventListeners() {
    initAudioPlayer();
    setupFolderAndUploadEvents();
    setupSettingsAndLogsEvents();

    document.getElementById('btn-return-kiosk').onclick = async () => {
        stopAndCloseAudioPlayer();
        try {
            await bridge.send('logoutAdmin');
        } catch (e) {
            await showDialog({ title: 'חזרה לנעילה', message: `שגיאה בחזרה לנעילה: ${e.message}`, type: 'error' });
        }
    };

    // Windows Maintenance Exit
    document.getElementById('btn-exit-maintenance').onclick = async () => {
        const confirmed = await showConfirm({
            title: 'יציאה למצב תחזוקה',
            message: 'אזהרה: פעולה זו תסגור את ה-Lockdown ותפתח את שולחן העבודה של Windows לצורך עדכונים ותחזוקה.\nהאם להמשיך?',
            confirmText: 'צא לתחזוקה',
            cancelText: 'ביטול',
            isDestructive: true
        });
        if (confirmed) {
            try {
                await bridge.send('requestMaintenanceExit', { reason: 'AdminRequested' });
            } catch (e) {
                await showDialog({ title: 'שגיאה', message: `שגיאה: ${e.message}`, type: 'error' });
            }
        }
    };

    // Requests search filter
    const searchReqInput = document.getElementById('req-search-filter');
    if (searchReqInput) {
        searchReqInput.addEventListener('input', () => {
            const query = searchReqInput.value.trim().toLowerCase();
            if (!query) {
                renderPendingRequestsTable(state.pendingRequests);
                return;
            }
            const filtered = (state.pendingRequests || []).filter(r =>
                (r.lessonName && r.lessonName.toLowerCase().includes(query)) ||
                (r.studentName && r.studentName.toLowerCase().includes(query)) ||
                (r.originalFileName && r.originalFileName.toLowerCase().includes(query)) ||
                (r.requestedTargetFolderPath && r.requestedTargetFolderPath.toLowerCase().includes(query)) ||
                (r.note && r.note.toLowerCase().includes(query))
            );
            renderPendingRequestsTable(filtered);
        });
    }

    // Attach OnScreenKeyboard in Admin
    if (window.OnScreenKeyboard) {
        const upName = document.getElementById('admin-up-lesson-name');
        const newAdminPwd = document.getElementById('admin-new-password-input');
        const contentPin = document.getElementById('content-pin-input');
        const studioName = document.getElementById('cfg-studio-name');
        const promptText = document.getElementById('cfg-idle-prompt');
        const lessonsRoot = document.getElementById('cfg-lessons-root');
        const searchReq = document.getElementById('req-search-filter');

        if (upName) window.OnScreenKeyboard.attach(upName, { layout: 'he' });
        if (newAdminPwd) window.OnScreenKeyboard.attach(newAdminPwd, { layout: 'en' });
        if (contentPin) window.OnScreenKeyboard.attach(contentPin, { layout: 'numeric' });
        if (studioName) window.OnScreenKeyboard.attach(studioName, { layout: 'he' });
        if (promptText) window.OnScreenKeyboard.attach(promptText, { layout: 'he' });
        if (lessonsRoot) window.OnScreenKeyboard.attach(lessonsRoot, { layout: 'en' });
        if (searchReq) window.OnScreenKeyboard.attach(searchReq, { layout: 'he' });
        if (inputFolderNewPwd) window.OnScreenKeyboard.attach(inputFolderNewPwd, { layout: 'numeric' });
    }
}

// --------------------------------------------------------------------------
// Initialization
// --------------------------------------------------------------------------
async function initAdmin() {
    initStatusBar(elClock, elDate);
    setupNavigation();
    setupEventListeners();

    bridge.on('drivesChanged', (drives) => updateAdminDrives(drives));
    bridge.on('requestsUpdated', () => {
        if (document.getElementById('pane-requests').classList.contains('active')) {
            loadPendingRequests();
        } else if (document.getElementById('pane-dashboard').classList.contains('active')) {
            refreshDashboard();
        }
    });
    bridge.on('logsUpdated', () => {
        if (document.getElementById('pane-logs').classList.contains('active')) {
            loadLogs();
        }
    });
    bridge.on('folderTreeChanged', () => {
        state.folderTree = null;
        if (document.getElementById('pane-folders').classList.contains('active')) {
            initAdminFolderExplorer();
        }
    });

    try {
        const drives = await bridge.send('getConnectedDrives');
        updateAdminDrives(drives || []);
    } catch (e) {
        console.error('getConnectedDrives error:', e);
    }
}

if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initAdmin);
} else {
    initAdmin();
}
