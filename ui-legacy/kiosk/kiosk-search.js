// ==========================================================================
// KIOSK SEARCH - Main Screen File and Folder Search
// ==========================================================================

function formatFileSize(bytes) {
    if (!bytes || bytes <= 0) return '0 MB';
    const mb = bytes / (1024 * 1024);
    if (mb < 0.1) return (bytes / 1024).toFixed(1) + ' KB';
    return mb.toFixed(1) + ' MB';
}

function initMainScreenSearch() {
    const elInput = document.getElementById('main-search-input');
    const elClearBtn = document.getElementById('btn-clear-main-search');
    const elDoSearchBtn = document.getElementById('btn-do-main-search');
    const elCloseBtn = document.getElementById('btn-close-main-search');
    const elResultsPanel = document.getElementById('main-search-results-panel');

    if (!elInput) return;

    if (window.OnScreenKeyboard) {
        window.OnScreenKeyboard.attach(elInput, { layout: 'he' });
    }

    // הקלדה: עדכון תצוגת כפתור הניקוי בלבד ללא ביצוע חיפוש אוטומטי
    elInput.addEventListener('input', () => {
        const val = elInput.value.trim();
        if (elClearBtn) {
            elClearBtn.style.display = val ? 'flex' : 'none';
        }
        if (!val) {
            if (elResultsPanel) elResultsPanel.style.display = 'none';
        }
    });

    const triggerSearch = () => {
        const val = elInput.value.trim();
        if (!val) {
            if (elResultsPanel) elResultsPanel.style.display = 'none';
            return;
        }

        // דרישה: חיפוש רק מ-4 אותיות ומעלה
        if (val.length < 4) {
            if (elResultsPanel) elResultsPanel.style.display = 'flex';
            const elResultsCount = document.getElementById('main-search-results-count');
            const elResultsList = document.getElementById('main-search-list');
            if (elResultsCount) elResultsCount.textContent = 'חיפוש שיעורים';
            if (elResultsList) {
                elResultsList.innerHTML = `
                    <div class="main-search-empty" style="color: var(--gold-primary, #C99A3E); font-size: 1.05rem; padding: 28px 16px;">
                        <span>יש להזין לפחות 4 אותיות לחיפוש</span>
                    </div>
                `;
            }
            return;
        }

        handleMainSearch(val);
    };

    elInput.addEventListener('keydown', (e) => {
        if (e.key === 'Enter') {
            e.preventDefault();
            triggerSearch();
        } else if (e.key === 'Escape') {
            if (elResultsPanel) elResultsPanel.style.display = 'none';
        }
    });

    if (elDoSearchBtn) {
        elDoSearchBtn.addEventListener('click', () => {
            triggerSearch();
        });
    }

    if (elClearBtn) {
        elClearBtn.addEventListener('click', () => {
            elInput.value = '';
            elClearBtn.style.display = 'none';
            if (elResultsPanel) elResultsPanel.style.display = 'none';
            elInput.focus();
        });
    }

    if (elCloseBtn) {
        elCloseBtn.addEventListener('click', () => {
            if (elResultsPanel) elResultsPanel.style.display = 'none';
            if (window.OnScreenKeyboard) window.OnScreenKeyboard.close();
        });
    }
}

async function handleMainSearch(query) {
    const elResultsPanel = document.getElementById('main-search-results-panel');
    const elResultsCount = document.getElementById('main-search-results-count');
    const elResultsList = document.getElementById('main-search-list');

    if (!elResultsPanel || !elResultsList) return;

    elResultsPanel.style.display = 'flex';
    if (elResultsCount) elResultsCount.textContent = 'מחפש שיעורים...';
    elResultsList.innerHTML = '<div style="padding: 24px; text-align: center; color: var(--text-secondary, #94a3b8); font-size: 1.05rem;">מחפש שיעורים במערכת...</div>';

    try {
        const results = await bridge.send('searchFolderTree', { query });
        const currentVal = document.getElementById('main-search-input')?.value.trim() || '';
        if (currentVal !== query) return;

        renderMainSearchResults(results, query);
    } catch (err) {
        elResultsList.innerHTML = `<div style="padding: 20px; text-align: center; color: #ef4444;">שגיאה בביצוע החיפוש: ${escapeHtml(err.message || err)}</div>`;
    }
}

function renderMainSearchResults(results, query) {
    const elResultsCount = document.getElementById('main-search-results-count');
    const elResultsList = document.getElementById('main-search-list');
    if (!elResultsList) return;

    let files = [];
    let folders = [];

    if (Array.isArray(results)) {
        files = results;
    } else if (results && typeof results === 'object') {
        files = Array.isArray(results.files) ? results.files : (Array.isArray(results.Files) ? results.Files : []);
        folders = Array.isArray(results.folders) ? results.folders : (Array.isArray(results.Folders) ? results.Folders : []);
    }

    const totalCount = files.length + folders.length;
    if (elResultsCount) {
        if (folders.length > 0 && files.length > 0) {
            elResultsCount.textContent = `תוצאות חיפוש (${folders.length} תיקיות, ${files.length} שיעורים)`;
        } else if (folders.length > 0) {
            elResultsCount.textContent = `תוצאות חיפוש (${folders.length} תיקיות)`;
        } else {
            elResultsCount.textContent = `תוצאות חיפוש (${files.length} שיעורים)`;
        }
    }

    if (totalCount === 0) {
        elResultsList.innerHTML = `
            <div class="main-search-empty">
                לא נמצאו שיעורים או תיקיות התואמים לחיפוש <strong>"${escapeHtml(query)}"</strong>
                <small>הערה: שיעורים ותיקיות מוגנים בסיסמה אינם נכללים בחיפוש</small>
            </div>
        `;
        return;
    }

    elResultsList.innerHTML = '';

    // 1. הצגת תיקיות שנמצאו
    folders.forEach(folder => {
        const folderName = folder.name || folder.Name || '';
        const relPath = folder.relativePath || folder.RelativePath || '';
        const normRel = relPath.replace(/\\/g, '/');
        const lastSlash = normRel.lastIndexOf('/');
        const parentPath = lastSlash >= 0 ? normRel.substring(0, lastSlash) : '';
        const displayParent = parentPath ? parentPath.replace(/\//g, ' > ') : 'שיעורים';
        const fileCount = folder.fileCount ?? folder.FileCount ?? 0;
        const countText = fileCount > 0 ? `${fileCount} שיעורים` : 'תיקייה';

        const item = document.createElement('div');
        item.className = 'main-search-item main-search-folder-item';
        item.innerHTML = `
            <div class="main-search-item-info">
                <div class="main-search-item-title">
                    <span style="font-size: 1.25rem;">📁</span>
                    <span style="color: var(--gold-highlight, #E8C56A); font-weight: 700;">${escapeHtml(folderName)}</span>
                </div>
                <div class="main-search-item-path">
                    <span>מיקום: ${escapeHtml(displayParent)}</span>
                </div>
            </div>
            <div class="main-search-item-actions">
                <span class="main-search-item-size" style="color: var(--gold-highlight, #E8C56A); background: rgba(232, 197, 106, 0.1); border-color: var(--gold-subtle-line, #6F5225);">${escapeHtml(countText)}</span>
                <button type="button" class="main-search-item-btn" style="background: var(--bg-card, #151E2C); border-color: var(--gold-subtle-line, #6F5225); color: var(--gold-primary, #C99A3E);">פתח תיקייה ←</button>
            </div>
        `;

        item.addEventListener('click', () => {
            handleSelectSearchFolder(folder);
        });

        elResultsList.appendChild(item);
    });

    // 2. הצגת קבצים שנמצאו
    files.forEach(file => {
        const fileName = file.fileName || file.FileName || '';
        const rawRel = file.relativePath || file.RelativePath || '';
        const normRel = rawRel.replace(/\\/g, '/');
        const lastSlash = normRel.lastIndexOf('/');
        const folderPath = lastSlash >= 0 ? normRel.substring(0, lastSlash) : '';
        const displayPath = folderPath ? folderPath.replace(/\//g, ' > ') : 'ראשי';
        const sizeBytes = file.sizeBytes ?? file.SizeBytes ?? 0;
        const formattedSize = file.formattedSize || formatFileSize(sizeBytes);

        const item = document.createElement('div');
        item.className = 'main-search-item';
        item.innerHTML = `
            <div class="main-search-item-info">
                <div class="main-search-item-title">
                    <svg viewBox="0 0 24 24" width="18" height="18" fill="#C99A3E">
                        <path d="M12 3v10.55c-.59-.34-1.27-.55-2-.55-2.21 0-4 1.79-4 4s1.79 4 4 4 4-1.79 4-4V7h4V3h-6z"/>
                    </svg>
                    <span>${escapeHtml(fileName)}</span>
                </div>
                <div class="main-search-item-path">
                    <span>📁 ${escapeHtml(displayPath)}</span>
                </div>
            </div>
            <div class="main-search-item-actions">
                <span class="main-search-item-size">${escapeHtml(formattedSize)}</span>
                <button type="button" class="main-search-item-btn">בחר להעתקה ✓</button>
            </div>
        `;

        item.addEventListener('click', () => {
            handleSelectSearchResult(file, folderPath);
        });

        elResultsList.appendChild(item);
    });
}

async function handleSelectSearchFolder(folder) {
    const elResultsPanel = document.getElementById('main-search-results-panel');
    if (elResultsPanel) elResultsPanel.style.display = 'none';
    if (window.OnScreenKeyboard) window.OnScreenKeyboard.close();

    const rawPath = folder.relativePath || folder.RelativePath || '';
    const folderPath = rawPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
    await switchView('copy', folderPath);
}

async function handleSelectSearchResult(file, folderPath) {
    const elResultsPanel = document.getElementById('main-search-results-panel');
    if (elResultsPanel) elResultsPanel.style.display = 'none';
    if (window.OnScreenKeyboard) window.OnScreenKeyboard.close();

    // חילוץ מדויק של נתיב תיקיית האב
    let targetFolderPath = folderPath;
    if (targetFolderPath === undefined || targetFolderPath === null) {
        const rawRel = file.relativePath || file.RelativePath || '';
        const normRel = rawRel.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
        const lastSlash = normRel.lastIndexOf('/');
        targetFolderPath = lastSlash >= 0 ? normRel.substring(0, lastSlash) : '';
    }
    const normFolderPath = (targetFolderPath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');

    // 1. מעבר לתצוגת העתקה וטעינה ישירה של תיקיית האב של השיעור
    await switchView('copy', normFolderPath);

    // 2. סימון הקובץ הנבחר להעתקה
    const key = getFileSelectionKey(file);
    const size = file.sizeBytes ?? file.SizeBytes ?? 0;
    const fileName = file.fileName || file.name || (file.relativePath || '').split(/[/\\]/).pop();

    state.selectedFiles.set(key, {
        sourcePath: file.fullPath || file.FullPath || key,
        relativeDestinationPath: fileName,
        sizeBytes: size,
        folderPath: normFolderPath,
        folderPassword: getPasswordForFolder(normFolderPath)
    });

    // 3. רענון טבלה ומונים
    if (state.currentFolderNode) {
        renderFilesTable(state.currentFolderNode);
    }
    updateSelectionSummary();
}
