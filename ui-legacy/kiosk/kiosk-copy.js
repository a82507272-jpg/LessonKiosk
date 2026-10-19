// ==========================================================================
// KIOSK COPY - Copy Operations, Destination Selector, Progress Modal & Floating Widget
// ==========================================================================

function updateSelectionSummary() {
    const allFilesMap = new Map();

    // 1. Files from selected folders (recursive)
    let estimatedFolderFilesCount = 0;
    for (const [folderPath, folderNode] of state.selectedFolders.entries()) {
        const folderPwd = getPasswordForFolder(folderPath);
        const folderFiles = getFilesInFolderRecursive(folderNode);
        if (folderFiles.length > 0) {
            folderFiles.forEach(f => {
                const key = f.fullPath || f.FullPath;
                if (!allFilesMap.has(key)) {
                    allFilesMap.set(key, {
                        sourcePath: key,
                        relativeDestinationPath: f.relativePath || f.RelativePath,
                        sizeBytes: f.sizeBytes ?? f.SizeBytes ?? 0,
                        folderPath: folderPath,
                        folderPassword: folderPwd
                    });
                }
            });
        } else {
            const stats = getFolderTotalStats(folderNode);
            estimatedFolderFilesCount += stats.count;
        }
    }

    // 2. Directly selected files
    for (const [key, item] of state.selectedFiles.entries()) {
        if (!allFilesMap.has(key)) {
            allFilesMap.set(key, item);
        }
    }

    let totalBytes = 0;
    for (const f of allFilesMap.values()) {
        totalBytes += (f.sizeBytes ?? 0);
    }

    const count = allFilesMap.size + estimatedFolderFilesCount;
    const mb = (totalBytes / (1024 * 1024)).toFixed(0);

    const folderCount = state.selectedFolders.size;
    if (elSelFilesCount) {
        if (folderCount > 0 && state.selectedFiles.size === 0) {
            elSelFilesCount.textContent = `${count} קבצים נבחרו (${folderCount} תיקיות)`;
        } else if (folderCount > 0) {
            elSelFilesCount.textContent = `${count} קבצים נבחרו (${folderCount} תיקיות)`;
        } else {
            elSelFilesCount.textContent = `${count} קבצים נבחרו`;
        }
    }
    if (elSelFilesSize) {
        if (totalBytes > 0) {
            elSelFilesSize.textContent = `סה"כ: ${mb} MB`;
        } else if (count > 0) {
            elSelFilesSize.textContent = '';
        } else {
            elSelFilesSize.textContent = 'סה"כ: 0 MB';
        }
    }

    const targetDriveLetter = elTargetDriveSelect ? elTargetDriveSelect.value : (state.connectedDrives[0] ? state.connectedDrives[0].driveLetter : '');
    const currentDrive = state.connectedDrives.find(d => d.driveLetter === targetDriveLetter) || state.connectedDrives[0];
    const availableFreeBytes = currentDrive ? (currentDrive.availableFreeSpaceBytes || currentDrive.totalFreeSpaceBytes || 0) : 0;

    let isSpaceExceeded = false;
    if (elSelFilesSpace) {
        if (totalBytes > 0) {
            if (availableFreeBytes > 0 && totalBytes > availableFreeBytes) {
                isSpaceExceeded = true;
                const excessMb = ((totalBytes - availableFreeBytes) / (1024 * 1024)).toFixed(0);
                elSelFilesSpace.className = 'sel-space-highlight space-warning';
                elSelFilesSpace.textContent = `⚠️ חריגה משטח פנוי! חסרים ${excessMb} MB`;
            } else if (availableFreeBytes > 0) {
                const remainingGb = ((availableFreeBytes - totalBytes) / (1024 * 1024 * 1024)).toFixed(1);
                elSelFilesSpace.className = 'sel-space-highlight';
                elSelFilesSpace.textContent = `נותרו כ-${remainingGb} GB פנויים ב-USB`;
            } else {
                elSelFilesSpace.className = 'sel-space-highlight';
                elSelFilesSpace.textContent = '';
            }
        } else if (availableFreeBytes > 0) {
            const freeGb = (availableFreeBytes / (1024 * 1024 * 1024)).toFixed(1);
            elSelFilesSpace.className = 'sel-space-highlight';
            elSelFilesSpace.textContent = `פנוי ב-USB: כ-${freeGb} GB`;
        } else {
            elSelFilesSpace.textContent = '';
        }
    }

    if (elBtnStartCopy) {
        elBtnStartCopy.disabled = (count === 0 && folderCount === 0) || isSpaceExceeded;
    }

    if (elBtnStartCopyText) {
        elBtnStartCopyText.textContent = state.isCopying ? '+ הוסף להעתקה' : 'העתק שיעורים';
    }
}

function toggleSelectAll(checked) {
    getKioskExplorer().toggleSelectAll(checked);
}


// Prompt for copy destination folder (constrained strictly to 'שיעורים שהועתקו' and its subfolders)
async function promptDestinationFolder(driveLetter) {
    let managedUsbRoot = '';
    try {
        const res = await bridge.send('resolveUsbDestination', { driveLetter });
        if (res && res.destinationPath) {
            managedUsbRoot = res.destinationPath;
        }
    } catch (e) {
        console.warn('Could not resolve destination path:', e);
    }

    if (!managedUsbRoot) {
        // Fallback: use default naming under driveLetter
        const root = driveLetter.endsWith('\\') || driveLetter.endsWith('/') ? driveLetter : driveLetter + '\\';
        managedUsbRoot = root + 'שיעורים שהועתקו';
    }

    const modalChoice = document.getElementById('modal-copy-dest-choice');
    const btnDefault = document.getElementById('btn-dest-default');
    const btnCustom = document.getElementById('btn-dest-custom');
    const btnCancel = document.getElementById('btn-dest-cancel');
    const descEl = document.getElementById('dest-choice-default-desc');

    const defaultFolderName = managedUsbRoot.split(/[/\\]/).filter(Boolean).pop() || 'שיעורים שהועתקו';
    if (descEl) {
        descEl.textContent = `${defaultFolderName} (העתקה ישירה ומהירה)`;
    }

    return new Promise((resolve) => {
        let isResolved = false;

        const cleanup = () => {
            if (modalChoice) modalChoice.classList.remove('active');
            btnDefault?.removeEventListener('click', onDefault);
            btnCustom?.removeEventListener('click', onCustom);
            btnCancel?.removeEventListener('click', onCancel);
        };

        const onDefault = () => {
            if (isResolved) return;
            isResolved = true;
            cleanup();
            resolve({
                cancelled: false,
                destinationFolder: managedUsbRoot,
                folderLabel: defaultFolderName
            });
        };

        const onCustom = async () => {
            if (isResolved) return;
            cleanup();

            try {
                const res = await window.FileExplorerComponent.open({
                    mode: 'folder',
                    startPath: managedUsbRoot,
                    rootConstraint: managedUsbRoot,
                    allowedUsbRoot: managedUsbRoot,
                    managementActions: { createFolder: true },
                    title: 'בחר או צור תת-תיקייה בתוך ' + defaultFolderName,
                    confirmText: 'העתק לכאן'
                });

                if (res.cancelled || !res.paths || res.paths.length === 0) {
                    isResolved = true;
                    resolve({ cancelled: true });
                    return;
                }

                const selectedPath = res.paths[0];
                let label = selectedPath;
                if (selectedPath.toLowerCase() === managedUsbRoot.toLowerCase()) {
                    label = defaultFolderName;
                } else if (selectedPath.toLowerCase().startsWith(managedUsbRoot.toLowerCase())) {
                    const rel = selectedPath.substring(managedUsbRoot.length).replace(/^[/\\]+/, '');
                    label = `${defaultFolderName}/${rel}`;
                } else {
                    label = selectedPath.split(/[/\\]/).filter(Boolean).pop() || defaultFolderName;
                }

                isResolved = true;
                resolve({
                    cancelled: false,
                    destinationFolder: selectedPath,
                    folderLabel: label
                });
            } catch (err) {
                console.error('Error in custom destination explorer:', err);
                isResolved = true;
                resolve({ cancelled: true });
            }
        };

        const onCancel = () => {
            if (isResolved) return;
            isResolved = true;
            cleanup();
            resolve({ cancelled: true });
        };

        btnDefault?.addEventListener('click', onDefault);
        btnCustom?.addEventListener('click', onCustom);
        btnCancel?.addEventListener('click', onCancel);

        if (modalChoice) {
            modalChoice.classList.add('active');
        } else {
            // Fallback if modal DOM is missing
            onDefault();
        }
    });
}

// Copy Action
async function handleStartCopy() {
    const targetDrive = elTargetDriveSelect?.value || (state.connectedDrives[0] ? state.connectedDrives[0].driveLetter : '');
    if (!targetDrive) {
        await showDialog({ title: 'יעד העתקה חסר', message: 'אנא חבר כונן USB ובחר כונן יעד להעתקה.', type: 'warning' });
        return;
    }

    // Build the set of all files to copy from selectedFiles and selectedFolders
    const allFilesMap = new Map();

    // From selected folders (recursive)
    for (const [folderPath, folderNode] of state.selectedFolders.entries()) {
        const folderPwd = getPasswordForFolder(folderPath);
        let folderFiles = [];
        try {
            // טעינה רקורסיבית ממוקדת של קבצי התיקייה ישירות מה-Backend
            folderFiles = await bridge.send('getFolderFiles', {
                folderPath: folderPath,
                password: folderPwd,
                recursive: true
            });
        } catch (err) {
            console.warn('Failed to load recursive files via getFolderFiles, falling back to in-memory:', err);
            folderFiles = getFilesInFolderRecursive(folderNode);
        }

        const normFolderPath = (folderPath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
        const folderBaseName = folderNode?.name || (normFolderPath ? normFolderPath.split('/').filter(Boolean).pop() : '') || '';

        (folderFiles || []).forEach(f => {
            const key = f.fullPath || f.FullPath;
            if (!allFilesMap.has(key)) {
                const rawRel = (f.relativePath || f.RelativePath || '').replace(/\\/g, '/').replace(/^\/+/, '');
                let subRel = '';
                if (normFolderPath && rawRel.toLowerCase().startsWith(normFolderPath.toLowerCase() + '/')) {
                    subRel = rawRel.substring(normFolderPath.length + 1);
                } else if (normFolderPath && rawRel.toLowerCase() === normFolderPath.toLowerCase()) {
                    subRel = f.fileName || f.name || rawRel.split('/').pop();
                } else {
                    subRel = f.fileName || f.name || rawRel.split('/').pop();
                }

                // מבנה התיקייה משוחזר ביעד עם שם התיקייה שנבחרה בראשה
                const relDest = folderBaseName ? `${folderBaseName}/${subRel}` : subRel;

                allFilesMap.set(key, {
                    sourcePath: key,
                    relativeDestinationPath: relDest,
                    folderPassword: folderPwd || getPasswordForFolder(f.relativePath || f.RelativePath)
                });
            }
        });
    }

    // From directly selected files
    for (const [key, item] of state.selectedFiles.entries()) {
        if (!allFilesMap.has(key)) {
            const fileName = item.fileName || (item.relativeDestinationPath ? item.relativeDestinationPath.split(/[/\\]/).pop() : '') || (item.sourcePath ? item.sourcePath.split(/[/\\]/).pop() : '');
            allFilesMap.set(key, {
                sourcePath: item.sourcePath || item.fullPath || item.FullPath,
                relativeDestinationPath: fileName,
                folderPassword: item.folderPassword || getPasswordForFolder(item.folderPath)
            });
        }
    }

    if (allFilesMap.size === 0) {
        await showDialog({ title: 'בחירת קבצים', message: 'לא נבחרו קבצים להעתקה.', type: 'warning' });
        return;
    }

    const files = [];
    const folderPasswords = {};

    for (const f of allFilesMap.values()) {
        const srcPath = f.sourcePath;
        const relPath = f.relativeDestinationPath || srcPath.split(/[/\\]/).pop();
        if (!srcPath) continue;

        files.push({
            sourcePath: srcPath,
            relativeDestinationPath: relPath,
            folderPassword: f.folderPassword || undefined
        });

        if (f.folderPassword) {
            folderPasswords[relPath] = f.folderPassword;
        }
    }

    for (const [folderPath, pwd] of state.folderPasswords.entries()) {
        if (pwd) {
            folderPasswords[folderPath] = pwd;
        }
    }

    const folderPassword = (state.currentPath && getPasswordForFolder(state.currentPath))
        || Object.values(folderPasswords)[0]
        || null;

    if (files.length === 0) {
        await showDialog({ title: 'בחירת קבצים', message: 'לא נבחרו קבצים תקינים להעתקה.', type: 'warning' });
        return;
    }

    if (state.isCopying && state.activeJobId) {
        // צרף קבצים נוספים לעבודת ההעתקה הפעילה ברקע
        try {
            await bridge.send('appendCopy', {
                jobId: state.activeJobId,
                targetDrive,
                destinationFolder: state.currentCopyDestFolder,
                files,
                folderPassword,
                folderPasswords
            });

            // סימון הקבצים ברשימת הקבצים שבתהליך העתקה
            files.forEach(f => {
                const norm = (f.sourcePath || '').replace(/\\/g, '/').toLowerCase();
                state.activeCopyFilePaths.add(norm);
            });

            // איפוס סל הבחירה כדי שהמשתמש יוכל להמשיך לבחור עוד
            state.selectedFiles.clear();
            state.selectedFolders.clear();
            updateSelectionSummary();
            renderFilesTable(state.currentFolderNode);

            showToast(`✅ ${files.length} שיעורים נוספו בהצלחה להעתקה!`);
            return;
        } catch (e) {
            await showDialog({ title: 'שגיאה בהוספת קבצים להעתקה', message: `לא ניתן לצרף קבצים להעתקה:\n${e.message}`, type: 'error' });
            return;
        }
    }

    // בחירת יעד העתקה (ברירת מחדל או תת-תיקייה בתוך 'שיעורים שהועתקו')
    const destChoice = await promptDestinationFolder(targetDrive);
    if (destChoice.cancelled) {
        return;
    }

    state.currentCopyDestFolder = destChoice.destinationFolder;
    state.currentCopyDestLabel = destChoice.folderLabel;

    // Reset state flags and open modal IMMEDIATELY before sending request
    state.isCopying = true;
    state.copyCompleted = false;
    state.isProgressModalMinimized = false;

    // רישום קבצים ברשימת הקבצים שבהעתקה פעילה
    files.forEach(f => {
        const norm = (f.sourcePath || '').replace(/\\/g, '/').toLowerCase();
        state.activeCopyFilePaths.add(norm);
    });

    openCopyProgressModal(files.length);

    try {
        const job = await bridge.send('startCopy', {
            targetDrive,
            destinationFolder: state.currentCopyDestFolder,
            files,
            folderPassword,
            folderPasswords
        });
        state.activeJobId = job.jobId;

        // איפוס הבחירה בסרגל כדי שאם המשתמש ימזער וימשיך לבחור, יוכל לבחור קבצים חדשים
        state.selectedFiles.clear();
        state.selectedFolders.clear();
        updateSelectionSummary();
        renderFilesTable(state.currentFolderNode);

        // If copy completed while bridge.send was in flight, ensure modal is closed
        if (state.copyCompleted) {
            closeCopyProgressModal();
        }
    } catch (e) {
        state.isCopying = false;
        state.activeCopyFilePaths.clear();
        closeCopyProgressModal();
        updateSelectionSummary();
        renderFilesTable(state.currentFolderNode);
        await showDialog({ title: 'שגיאה בהעתקה', message: `שגיאה בהפעלת העתקה:\n${e.message}`, type: 'error' });
    }
}

function formatRemainingTime(seconds, isShort = false) {
    if (seconds === null || seconds === undefined || isNaN(seconds) || seconds <= 0) {
        return '';
    }
    const secs = Math.round(seconds);
    if (secs < 60) {
        return isShort ? `נותרו כ-${secs} שנ'` : `נותרו כ-${secs} שניות`;
    }
    const mins = Math.floor(secs / 60);
    const remSecs = secs % 60;
    if (mins < 60) {
        if (remSecs > 0) {
            return isShort ? `נותרו כ-${mins} דק' ו-${remSecs} שנ'` : `נותרו כ-${mins} דקות ו-${remSecs} שניות`;
        }
        return isShort ? `נותרו כ-${mins} דק'` : `נותרו כ-${mins} דקות`;
    }
    const hours = Math.floor(mins / 60);
    const remMins = mins % 60;
    if (remMins > 0) {
        return isShort ? `נותרו כ-${hours} שע' ו-${remMins} דק'` : `נותרו כ-${hours} שעות ו-${remMins} דקות`;
    }
    return isShort ? `נותרו כ-${hours} שע'` : `נותרו כ-${hours} שעות`;
}

function openCopyProgressModal(totalFilesCount = 0) {
    state.isProgressModalMinimized = false;
    if (elFloatingCopyWidget) elFloatingCopyWidget.style.display = 'none';

    const fillEl = document.getElementById('prog-fill');
    const nameEl = document.getElementById('prog-file-name');
    const countEl = document.getElementById('prog-count');
    const pctEl = document.getElementById('prog-pct');
    const speedEl = document.getElementById('prog-speed');
    const timeRemainingEl = document.getElementById('prog-time-remaining');

    if (fillEl) fillEl.style.width = '0%';
    if (nameEl) nameEl.textContent = 'מתחיל העתקה...';
    if (countEl) countEl.textContent = totalFilesCount > 0 ? `0 מתוך ${totalFilesCount} קבצים` : '0 מתוך 0 קבצים';
    if (pctEl) pctEl.textContent = '0%';
    if (speedEl) speedEl.textContent = '0 MB/s';
    if (timeRemainingEl) timeRemainingEl.textContent = '';

    if (modalCopyProg) {
        modalCopyProg.classList.add('active');
    }
}

function closeCopyProgressModal() {
    if (modalCopyProg) {
        modalCopyProg.classList.remove('active');
    }
    if (state.isCopying && !state.copyCompleted && state.isProgressModalMinimized) {
        if (elFloatingCopyWidget) elFloatingCopyWidget.style.display = 'flex';
    }
}

function updateCopyProgress(p) {
    if (!p) return;

    const fillEl = document.getElementById('prog-fill');
    const nameEl = document.getElementById('prog-file-name');
    const countEl = document.getElementById('prog-count');
    const pctEl = document.getElementById('prog-pct');
    const speedEl = document.getElementById('prog-speed');
    const timeRemainingEl = document.getElementById('prog-time-remaining');

    const percent = Math.min(100, Math.max(0, p.percentOverall ?? p.PercentOverall ?? 0));
    const roundedPct = Math.round(percent * 10) / 10;
    const fileName = p.currentFileName || p.CurrentFileName || 'מעתיק...';
    const currentIdx = p.currentFileIndex ?? p.CurrentFileIndex ?? 0;
    const totalFiles = p.totalFiles ?? p.TotalFiles ?? 0;
    const bps = p.bytesPerSecond ?? p.BytesPerSecond ?? 0;
    const mbSpeed = (bps / (1024 * 1024)).toFixed(1);

    // חישוב זמן משוער שנותר
    let remainingSeconds = p.estimatedSecondsRemaining ?? p.EstimatedSecondsRemaining ?? null;
    if ((remainingSeconds === null || remainingSeconds === undefined) && bps > 0) {
        const totalBytes = p.totalBytes ?? p.TotalBytes ?? 0;
        const totalTransferred = p.totalBytesTransferred ?? p.TotalBytesTransferred ?? 0;
        if (totalBytes > totalTransferred) {
            remainingSeconds = Math.ceil((totalBytes - totalTransferred) / bps);
        }
    }
    const timeRemainingText = formatRemainingTime(remainingSeconds, false);
    const timeRemainingShort = formatRemainingTime(remainingSeconds, true);

    // עדכון אלמנטים במודל המלא
    if (fillEl) fillEl.style.width = `${roundedPct}%`;
    if (pctEl) pctEl.textContent = `${roundedPct}%`;
    if (nameEl) nameEl.textContent = fileName;
    if (countEl && totalFiles > 0) countEl.textContent = `${currentIdx} מתוך ${totalFiles} קבצים`;
    if (speedEl) speedEl.textContent = `${mbSpeed} MB/s`;
    if (timeRemainingEl) timeRemainingEl.textContent = timeRemainingText;

    // עדכון אלמנטים בווידג'ט הצף
    if (elFcwPct) elFcwPct.textContent = `${roundedPct}%`;
    if (elFcwFill) elFcwFill.style.width = `${roundedPct}%`;
    if (elFcwTitle) elFcwTitle.textContent = fileName;
    if (elFcwSub && totalFiles > 0) {
        const timePart = timeRemainingShort ? ` | ${timeRemainingShort}` : '';
        elFcwSub.textContent = `${currentIdx} מתוך ${totalFiles} קבצים | ${mbSpeed} MB/s${timePart}`;
    }

    // בדיקה האם להציג מודל או ווידג'ט צף
    if (!state.isProgressModalMinimized) {
        if (modalCopyProg && !modalCopyProg.classList.contains('active') && state.isCopying && !state.copyCompleted) {
            modalCopyProg.classList.add('active');
        }
    } else {
        if (elFloatingCopyWidget && state.isCopying && !state.copyCompleted) {
            elFloatingCopyWidget.style.display = 'flex';
        }
    }
}

async function showCopyCompletionDialog(summary) {
    if (!summary) return;
    const statusLower = summary.statusLower || (summary.status || '').toLowerCase();
    const filesCompleted = summary.filesCompleted ?? 0;
    const filesFailed = summary.filesFailed ?? 0;
    const totalFiles = summary.totalFiles ?? 0;
    const destLabel = summary.destLabel || state.currentCopyDestLabel || 'שיעורים שהועתקו';

    if (statusLower === 'cancelled') {
        await showDialog('העתקת הקבצים בוטלה ע"י המשתמש.');
        return;
    }

    if (statusLower === 'faulted' || (filesCompleted === 0 && totalFiles > 0)) {
        await showDialog({
            title: 'העתקת קבצים נכשלה',
            message: `העתקת הקבצים נכשלה:\n${summary.errorMessage || 'שגיאה לא צפויה בהעתקה.'}`,
            type: 'error'
        });
        return;
    }

    if (statusLower === 'completedwitherrors' || filesFailed > 0) {
        await showDialog({
            title: 'העתקת קבצים',
            message: `ההעתקה הושלמה עם שגיאות:\n${filesCompleted} קבצים הועתקו בהצלחה, ${filesFailed} נכשלו.`,
            type: 'warning'
        });
        return;
    }

    await showDialog({
        title: 'העתקה הושלמה',
        message: `ההעתקה הושלמה בהצלחה!\n${filesCompleted} קבצים הועתקו לתיקיית '${destLabel}' בכונן ה-USB.`,
        type: 'success'
    });
}
