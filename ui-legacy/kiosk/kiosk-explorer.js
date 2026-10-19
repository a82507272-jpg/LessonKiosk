// ==========================================================================
// KIOSK EXPLORER - Unified File Explorer Integration for Kiosk Screen
// Delegating navigation, table rendering, sorting, breadcrumbs & selection
// to FileExplorerComponent.attach
// ==========================================================================

let pendingTreePromise = null;
let kioskExplorerInstance = null;

function getSkeletonTableHTML(rows = 6) {
    const widths = ['65%', '45%', '75%', '55%', '70%', '50%', '80%', '60%'];
    let html = '';
    for (let i = 0; i < rows; i++) {
        const nameWidth = widths[i % widths.length];
        html += `
            <tr class="skeleton-row">
                <td class="th-chk"><div class="skeleton-cell skeleton-chk"></div></td>
                <td><div class="skeleton-cell skeleton-name" style="width: ${nameWidth};"></div></td>
                <td style="text-align: center;"><div class="skeleton-cell skeleton-duration"></div></td>
                <td><div class="skeleton-cell skeleton-size"></div></td>
                <td style="direction: ltr; text-align: right;"><div class="skeleton-cell skeleton-date"></div></td>
            </tr>
        `;
    }
    return html;
}

function renderFilesTableSkeleton(rows = 6) {
    if (elFilesTbody) {
        elFilesTbody.innerHTML = getSkeletonTableHTML(rows);
    }
}

function findFolderNode(root, targetPath) {
    if (!root) return null;
    const normTarget = (targetPath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '').toLowerCase();
    const rawRootRel = root.relativePath ?? root.RelativePath ?? '';
    const normRoot = rawRootRel.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '').toLowerCase();
    if (normRoot === normTarget) return root;

    const children = root.subFolders || root.SubFolders || [];
    for (const sub of children) {
        const found = findFolderNode(sub, normTarget);
        if (found) return found;
    }
    return null;
}

function getFilesInFolderRecursive(folderNode) {
    if (!folderNode) return [];
    const result = [];
    if (folderNode.files && folderNode.files.length > 0) {
        result.push(...folderNode.files);
    }
    if (folderNode.subFolders && folderNode.subFolders.length > 0) {
        folderNode.subFolders.forEach(sub => {
            result.push(...getFilesInFolderRecursive(sub));
        });
    }
    return result;
}

function getFolderTotalStats(folderNode) {
    if (!folderNode) return { count: 0, bytes: 0 };
    if (folderNode.files && folderNode.files.length > 0) {
        const files = getFilesInFolderRecursive(folderNode);
        let bytes = 0;
        files.forEach(f => {
            bytes += (f.sizeBytes ?? f.SizeBytes ?? 0);
        });
        return { count: files.length, bytes };
    }
    function countRecursive(n) {
        if (!n) return 0;
        const rawCount = (n.fileCount !== undefined && n.fileCount !== null) ? n.fileCount : n.FileCount;
        let c = (rawCount !== undefined && rawCount >= 0) ? rawCount : (n.files ? n.files.length : 0);
        if (n.subFolders && n.subFolders.length > 0) {
            for (const sub of n.subFolders) {
                c += countRecursive(sub);
            }
        }
        return c;
    }
    return { count: countRecursive(folderNode), bytes: 0 };
}

function syncKioskSelection(details) {
    state.selectedFiles.clear();
    (details.selectedFiles || []).forEach(file => {
        const key = getFileSelectionKey(file);
        const folderRel = state.currentPath || (state.currentFolderNode ? state.currentFolderNode.relativePath : '');
        const fileName = file.fileName || file.name || (file.relativePath || '').split(/[/\\]/).pop();
        state.selectedFiles.set(key, {
            sourcePath: file.fullPath || file.FullPath || key,
            relativeDestinationPath: fileName,
            sizeBytes: file.sizeBytes ?? file.SizeBytes ?? 0,
            folderPath: folderRel,
            folderPassword: getPasswordForFolder(folderRel)
        });
    });

    state.selectedFolders.clear();
    (details.selectedFolders || []).forEach(sub => {
        const path = sub.path || sub.relativePath;
        const node = findFolderNode(state.folderTree, path) || sub;
        state.selectedFolders.set(path, node);
    });
}

function getKioskExplorer() {
    if (!kioskExplorerInstance) {
        kioskExplorerInstance = FileExplorerComponent.attach({
            tableBody: elFilesTbody,
            breadcrumbs: elBreadcrumbs,
            filterInput: document.getElementById('kiosk-filter-input'),
            clearFilterBtn: document.getElementById('btn-clear-kiosk-filter'),
            selectAll: elSelectAllChk,
            folderTitle: elCurrentFolderTitle,
            backButton: document.getElementById('btn-back-folder'),
            sortHeaders: document.querySelectorAll('.files-luxury-table th.th-sortable')
        }, {
            mode: 'both',
            title: 'שיעורים',
            allowMultiple: true,
            isKioskLayout: true,
            checkBlockedFolder: (folder, showNotice = true) => {
                const isBlocked = folder.isProtected && isProtectedFoldersBlocked();
                if (isBlocked && showNotice) {
                    showProtectedFolderBlockedNotice(folder.name || 'שיעורים');
                }
                return isBlocked;
            },
            getFileExtraDetails: (file) => {
                const key = getFileSelectionKey(file);
                const fullSource = file.fullPath || file.FullPath || '';
                const normSource = fullSource.replace(/\\/g, '/').toLowerCase();
                const isCurrentlyCopying = state.activeCopyFilePaths.has(normSource) || state.activeCopyFilePaths.has(key);
                const isCompleted = state.completedCopyFilePaths.has(normSource) || state.completedCopyFilePaths.has(key);
                return { isCurrentlyCopying, isCompleted };
            },
            dataLoader: async (path, password) => {
                if (!state.folderTree) {
                    state.folderTree = await bridge.send('getFolderTree');
                }
                const normTarget = (path || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
                const node = findFolderNode(state.folderTree, normTarget);
                if (!node) {
                    return await bridge.send('browseFolder', { path: normTarget, password, mode: 'both' });
                }

                if (!node.filesLoaded) {
                    if (node.files && node.files.length > 0) {
                        node.filesLoaded = true;
                    } else {
                        const files = await bridge.send('getFolderFiles', {
                            folderPath: node.relativePath || normTarget,
                            password: password
                        });
                        node.files = files || [];
                        node.fileCount = node.files.length;
                        node.filesLoaded = true;
                    }
                }

                return {
                    currentPath: node.relativePath || normTarget,
                    isProtected: !!node.isPasswordProtected,
                    folders: (node.subFolders || []).map(sf => ({
                        name: sf.name || sf.Name,
                        path: sf.relativePath || sf.RelativePath,
                        isProtected: !!sf.isPasswordProtected,
                        subFolderCount: (sf.subFolders || []).length
                    })),
                    files: node.files || []
                };
            },
            onNavigate: (path, currentData) => {
                const norm = (path || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');
                state.currentPath = norm;
                state.selectedFiles.clear();
                state.selectedFolders.clear();
                if (state.folderTree) {
                    state.currentFolderNode = findFolderNode(state.folderTree, norm);
                }
                updateSelectionSummary();
            },
            onSelectionChange: (details) => {
                syncKioskSelection(details);
                updateSelectionSummary();
            }
        });
    }
    return kioskExplorerInstance;
}

async function loadFolderTree(targetFolder = null) {
    if (!state.folderTree) {
        renderFilesTableSkeleton(6);
        if (!pendingTreePromise) {
            pendingTreePromise = bridge.send('getFolderTree');
        }
        try {
            const tree = await pendingTreePromise;
            state.folderTree = tree;
        } catch (e) {
            console.error('Error loading folder tree:', e);
            if (elFilesTbody) {
                elFilesTbody.innerHTML = `<tr><td colspan="5" class="text-center text-danger" style="padding: 30px;">שגיאה בטעינת תיקיות: ${escapeHtml(e.message)}</td></tr>`;
            }
            pendingTreePromise = null;
            return;
        } finally {
            pendingTreePromise = null;
        }
    }

    const pathToNavigate = targetFolder !== null ? targetFolder : (state.currentPath || '');
    await navigateToFolder(pathToNavigate);
}

async function navigateToFolder(path) {
    const explorer = getKioskExplorer();
    const normPath = (path || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '');

    const node = findFolderNode(state.folderTree, normPath);
    if (node && node.isPasswordProtected && isProtectedFoldersBlocked()) {
        showProtectedFolderBlockedNotice(node.name);
        if (normPath !== '') {
            await navigateToFolder('');
        }
        return;
    }

    state.currentPath = normPath;
    state.currentFolderNode = node;

    // Sync selections into explorer instance
    explorer.selectedPaths.clear();
    state.selectedFiles.forEach((_, key) => explorer.selectedPaths.add(key));
    state.selectedFolders.forEach((_, fPath) => explorer.selectedPaths.add(fPath));

    await explorer.navigateTo(normPath);
}

function renderFilesTable(node = null) {
    const explorer = getKioskExplorer();
    // Sync external selections (e.g. from search or cart drawer) into explorer
    explorer.selectedPaths.clear();
    state.selectedFiles.forEach((_, key) => explorer.selectedPaths.add(key));
    state.selectedFolders.forEach((_, fPath) => explorer.selectedPaths.add(fPath));
    explorer.renderTable();
}

function updateSortHeaders() {
    const explorer = getKioskExplorer();
    explorer.updateSortHeaders();
}

function initKioskExplorer() {
    return getKioskExplorer();
}

async function enterSubFolder(node) {
    // Single click enters subfolder directly; if (e.target.closest('.th-chk')) toggles checkbox only
    if (node) {
        await navigateToFolder(node.relativePath || node.path);
    }
}
// Backward compatibility reference: enterSubFolder(); if (e.target.closest('.th-chk'))
