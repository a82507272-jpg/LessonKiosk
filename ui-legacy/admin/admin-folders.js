// ==========================================================================
// ADMIN FOLDERS - Folder Tree, Password Protection, and Upload Handlers
// ==========================================================================

function getTargetFolder() {
    if (state.adminExplorer) {
        if (state.adminExplorer.selectedPaths && state.adminExplorer.selectedPaths.size === 1) {
            const selectedPath = Array.from(state.adminExplorer.selectedPaths)[0];
            const subFolder = state.adminExplorer.currentData?.folders?.find(f => f.path === selectedPath);
            if (subFolder) {
                return {
                    path: subFolder.path,
                    name: subFolder.name,
                    isProtected: !!subFolder.isProtected
                };
            }
        }

        const path = state.adminExplorer.currentPath || '';
        const name = path ? path.split(/[\\/]/).pop() : 'שיעורים (תיקיית שורש)';
        const isProtected = state.adminExplorer.currentData ? !!state.adminExplorer.currentData.isProtected : false;
        return { path, name, isProtected };
    }
    return { path: '', name: 'שיעורים (תיקיית שורש)', isProtected: false };
}

function updateFolderPasswordToolbar() {
    const target = getTargetFolder();
    const btnProtect = document.getElementById('btn-protect-folder');
    const btnRemove = document.getElementById('btn-remove-folder-pwd');

    if (btnProtect) {
        btnProtect.textContent = target.isProtected ? '🔒 הגנת קוד אחראי (פעילה)' : '🔒 הפעל הגנת קוד אחראי';
    }
    if (btnRemove) {
        btnRemove.style.display = target.isProtected ? 'inline-block' : 'none';
        btnRemove.textContent = '🔓 הסר הגנת קוד אחראי';
    }
}

function initAdminFolderExplorer() {
    const container = document.getElementById('admin-file-explorer-container');
    if (!container) return;

    if (!state.adminExplorer) {
        state.adminExplorer = FileExplorerComponent.mount(container, {
            mode: 'both',
            allowMultiple: true,
            showSidebarTree: true,
            showActionButtons: false,
            managementActions: {
                createFolder: true,
                rename: true,
                delete: true
            },
            onNavigate: (currentPath, currentData) => {
                state.selectedFolder = currentPath;
                updateFolderPasswordToolbar();
            },
            onSelectionChange: (selectedPaths) => {
                state.selectedFiles = selectedPaths;
                updateFolderPasswordToolbar();
            }
        });
    } else {
        state.adminExplorer.loadCurrentFolder().then(() => updateFolderPasswordToolbar());
    }
}

async function handleRemoveFolderPassword() {
    const target = getTargetFolder();
    const confirmed = await showConfirm({
        title: 'הסרת הגנת תיקייה',
        message: `האם אתה בטוח שברצונך להסיר את הגנת קוד האחראי מהתיקייה "${target.name}"?`,
        confirmText: 'הסר הגנה',
        cancelText: 'ביטול',
        isDestructive: true
    });
    if (!confirmed) {
        return;
    }

    try {
        await bridge.send('removeFolderPassword', {
            folderPath: target.path
        });
        if (modalSetPwd) modalSetPwd.classList.remove('active');
        await showDialog({ title: 'הגנת תיקייה', message: 'הגנת התיקייה הוסרה בהצלחה!', type: 'success' });
        if (state.adminExplorer) {
            await state.adminExplorer.loadCurrentFolder();
            updateFolderPasswordToolbar();
        }
    } catch (e) {
        await showDialog({ title: 'שגיאה בהסרת הגנה', message: `שגיאה בהסרת ההגנה: ${e.message}`, type: 'error' });
    }
}

function populateUploadFolders() {
    if (!elUploadTargetFolder || !state.folderTree) return;
    elUploadTargetFolder.innerHTML = '<option value="">בחר תיקייה ▼</option>';

    const appendOpts = (node, prefix) => {
        if (!node) return;
        (node.subFolders || []).forEach(sub => {
            const opt = document.createElement('option');
            opt.value = sub.relativePath;
            opt.textContent = `${prefix}${sub.name}`;
            elUploadTargetFolder.appendChild(opt);
            appendOpts(sub, `${prefix}— `);
        });
    };
    appendOpts(state.folderTree, '');
}

function setupFolderAndUploadEvents() {
    // Protect Folder Button in Folders toolbar
    const btnProtectFolder = document.getElementById('btn-protect-folder');
    if (btnProtectFolder) {
        btnProtectFolder.onclick = () => {
            const target = getTargetFolder();
            document.getElementById('pwd-modal-folder-name').textContent = `הגנת תיקייה: ${target.name}`;
            const elSubText = document.getElementById('pwd-modal-sub-text');
            const btnConfirm = document.getElementById('btn-confirm-set-pwd');
            if (elSubText) {
                elSubText.textContent = target.isProtected
                    ? 'התיקייה מוגנת כעת תחת קוד האחראי. באפשרותך להסיר את ההגנה כדי לפתוח אותה לכל תלמיד.'
                    : 'התיקייה תוגן ותדרוש את "קוד האחראי" המשותף של העמדה לצפייה ולהעתקת שיעורים.';
            }
            if (btnConfirm) {
                btnConfirm.style.display = target.isProtected ? 'none' : 'inline-block';
            }
            const btnRemoveModal = document.getElementById('btn-remove-set-pwd');
            if (btnRemoveModal) {
                btnRemoveModal.style.display = target.isProtected ? 'inline-block' : 'none';
            }
            if (modalSetPwd) modalSetPwd.classList.add('active');
        };
    }

    const btnRemoveFolderPwd = document.getElementById('btn-remove-folder-pwd');
    if (btnRemoveFolderPwd) {
        btnRemoveFolderPwd.onclick = handleRemoveFolderPassword;
    }

    const btnRemoveSetPwd = document.getElementById('btn-remove-set-pwd');
    if (btnRemoveSetPwd) {
        btnRemoveSetPwd.onclick = handleRemoveFolderPassword;
    }

    // Upload to Folder Button
    const btnUploadToFolder = document.getElementById('btn-upload-to-folder');
    if (btnUploadToFolder) {
        btnUploadToFolder.onclick = () => {
            const currentPath = state.adminExplorer ? state.adminExplorer.currentPath : '';
            switchPane('pane-upload');
            if (elUploadTargetFolder) elUploadTargetFolder.value = currentPath;
        };
    }

    const btnCancelSetPwd = document.getElementById('btn-cancel-set-pwd');
    if (btnCancelSetPwd) {
        btnCancelSetPwd.onclick = () => {
            if (modalSetPwd) modalSetPwd.classList.remove('active');
        };
    }

    const btnConfirmSetPwd = document.getElementById('btn-confirm-set-pwd');
    if (btnConfirmSetPwd) {
        btnConfirmSetPwd.onclick = async () => {
            const target = getTargetFolder();

            try {
                await bridge.send('setFolderPassword', {
                    folderPath: target.path
                });
                if (modalSetPwd) modalSetPwd.classList.remove('active');
                await showDialog({ title: 'הגנת תיקייה', message: 'התיקייה הוגנה בהצלחה תחת קוד האחראי!', type: 'success' });
                if (state.adminExplorer) {
                    await state.adminExplorer.loadCurrentFolder();
                    updateFolderPasswordToolbar();
                }
            } catch (e) {
                await showDialog({ title: 'שגיאה בהגנת תיקייה', message: `שגיאה: ${e.message}`, type: 'error' });
            }
        };
    }

    // Drag and Drop Zone in Upload
    if (elDragDropTarget && elUploadFileInput) {
        elDragDropTarget.onclick = () => elUploadFileInput.click();
        elUploadFileInput.onchange = () => {
            if (elUploadFileInput.files.length > 0) {
                const file = elUploadFileInput.files[0];
                const upLessonName = document.getElementById('admin-up-lesson-name');
                if (upLessonName) upLessonName.value = file.name.replace(/\.[^/.]+$/, '');
            }
        };
    }

    // Change Root Quick Button from Folders Pane
    const btnChangeRootQuick = document.getElementById('btn-change-root-quick');
    if (btnChangeRootQuick) {
        btnChangeRootQuick.onclick = () => {
            switchPane('pane-settings');
            const input = document.getElementById('cfg-lessons-root');
            if (input) {
                input.focus();
                input.scrollIntoView({ behavior: 'smooth' });
            }
        };
    }
}
