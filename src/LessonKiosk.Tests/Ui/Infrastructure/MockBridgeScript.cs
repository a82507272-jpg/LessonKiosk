namespace LessonKiosk.Tests.Ui.Infrastructure;

public static class MockBridgeScript
{
    public static string GetInitScript(string? defaultDrivesJson = null, string? foldersJson = null, string? configJson = null)
    {
        var drives = defaultDrivesJson ?? "[]";
        var config = configJson ?? @"{
            ""studioName"": ""שמעתא - עמדת שיעורים"",
            ""idlePromptText"": ""נא לחבר דיסק און-קי כדי להתחיל"",
            ""primaryColor"": ""#c89b3c"",
            ""secondaryColor"": ""#1e293b"",
            ""logoPath"": ""../shared/assets/crest.png"",
            ""kioskTitle"": ""שמעתא"",
            ""kioskSubtitle"": ""עמדת שיעורים""
        }";

        var folderTree = foldersJson ?? @"{
            ""name"": ""שיעורים"",
            ""relativePath"": """",
            ""isPasswordProtected"": false,
            ""files"": [],
            ""subFolders"": [
                {
                    ""name"": ""עיון"",
                    ""relativePath"": ""עיון"",
                    ""isPasswordProtected"": false,
                    ""files"": [
                        { ""fileName"": ""שיעור כללי.mp3"", ""fullPath"": ""C:\\Lessons\\עיון\\שיעור כללי.mp3"", ""relativePath"": ""עיון\\שיעור כללי.mp3"", ""sizeBytes"": 12000000, ""formattedSize"": ""11.4 MB"", ""fileExtension"": "".mp3"", ""lastModified"": ""2026-09-01T10:00:00"" }
                    ],
                    ""subFolders"": [
                        {
                            ""name"": ""בבא קמא"",
                            ""relativePath"": ""עיון/בבא קמא"",
                            ""isPasswordProtected"": false,
                            ""files"": [
                                { ""fileName"": ""שיעור 01 - מועד ומסוכן.mp3"", ""fullPath"": ""C:\\Lessons\\עיון\\בבא קמא\\שיעור 01 - מועד ומסוכן.mp3"", ""relativePath"": ""עיון\\בבא קמא\\שיעור 01 - מועד ומסוכן.mp3"", ""sizeBytes"": 15420000, ""formattedSize"": ""14.7 MB"", ""fileExtension"": "".mp3"", ""lastModified"": ""2026-09-01T10:00:00"" },
                                { ""fileName"": ""שיעור 02 - שור שנגח.mp3"", ""fullPath"": ""C:\\Lessons\\עיון\\בבא קמא\\שיעור 02 - שור שנגח.mp3"", ""relativePath"": ""עיון\\בבא קמא\\שיעור 02 - שור שנגח.mp3"", ""sizeBytes"": 18200000, ""formattedSize"": ""17.4 MB"", ""fileExtension"": "".mp3"", ""lastModified"": ""2026-09-02T10:00:00"" }
                            ],
                            ""subFolders"": []
                        }
                    ]
                },
                {
                    ""name"": ""סודי"",
                    ""relativePath"": ""סודי"",
                    ""isPasswordProtected"": true,
                    ""files"": [],
                    ""subFolders"": []
                },
                {
                    ""name"": ""הלכה"",
                    ""relativePath"": ""הלכה"",
                    ""isPasswordProtected"": false,
                    ""files"": [
                        { ""fileName"": ""הלכות שבת.mp3"", ""fullPath"": ""C:\\Lessons\\הלכה\\הלכות שבת.mp3"", ""relativePath"": ""הלכה\\הלכות שבת.mp3"", ""sizeBytes"": 25000000, ""formattedSize"": ""23.8 MB"", ""fileExtension"": "".mp3"", ""lastModified"": ""2026-09-03T10:00:00"" }
                    ],
                    ""subFolders"": []
                },
                {
                    ""name"": ""ריק"",
                    ""relativePath"": ""ריק"",
                    ""isPasswordProtected"": false,
                    ""files"": [],
                    ""subFolders"": []
                }
            ]
        }";

        return $$"""
        (() => {
            const listeners = [];
            window.chrome = window.chrome || {};
            window.chrome.webview = {
                addEventListener: (type, fn) => {
                    if (type === 'message') listeners.push(fn);
                },
                removeEventListener: (type, fn) => {
                    const idx = listeners.indexOf(fn);
                    if (idx >= 0) listeners.splice(idx, 1);
                },
                postMessage: (msg) => {
                    window.__mockBridge.handleMessage(msg);
                },
                _dispatchMessage: (data) => {
                    listeners.forEach(fn => {
                        try { fn({ data: data }); } catch(e) { console.error('[mockWebView Error]', e); }
                    });
                }
            };

            window.__mockBridge = {
                history: [],
                customHandlers: {},
                defaultResponses: {
                    getConnectedDrives: {{drives}},
                    getConfig: {{config}},
                    getFolderTree: {{folderTree}},
                    getFolders: {{folderTree}},
                    getFolderFiles: [],
                    verifyFolderPassword: { success: true, isValid: true },
                    validateFolderPassword: { success: true, isValid: true },
                    verifyContentPassword: { success: true, isValid: true },
                    changeContentPassword: { success: true },
                    loginAdmin: { success: true },
                    validateAdminPassword: { success: true, isValid: true },
                    verifyAdminPassword: { success: true, isValid: true },
                    startCopy: { success: true, taskId: 'copy_task_1' },
                    cancelCopy: { success: true },
                    submitRequest: { success: true },
                    getAdminLogs: [],
                    getLogs: [],
                    getRequests: [],
                    getPendingRequests: [],
                    approveRequest: { success: true },
                    rejectRequest: { success: true },
                    getSystemStats: { totalLessons: 3, totalSize: '58.6 MB', totalCopies: 12, pendingRequests: 1 },
                    updateConfig: { success: true },
                    setFolderPassword: { success: true },
                    resolveUsbDestination: { destinationPath: 'E:\\שיעורים שהועתקו' },
                    browseFolder: { currentPath: 'E:\\שיעורים שהועתקו', folders: [], files: [], isProtected: false },
                    pickAnnouncementFile: { success: true, fileName: 'announcement.docx', fileType: 'docx', content: '<p>הודעה לדוגמה</p>', isHtml: true }
                },
                handleMessage: function(msg) {
                    this.history.push(msg);
                    setTimeout(() => {
                        let resData = null;
                        let success = true;
                        let error = null;

                        if (this.customHandlers[msg.action]) {
                            try {
                                const custom = this.customHandlers[msg.action](msg.payload);
                                if (custom && custom.__isError) {
                                    success = false;
                                    error = custom.error;
                                } else {
                                    resData = custom;
                                }
                            } catch (e) {
                                success = false;
                                error = e.message;
                            }
                        } else if (msg.action === 'searchFolderTree') {
                            const query = (msg.payload && msg.payload.query ? msg.payload.query : '').toLowerCase();
                            const files = [];
                            const folders = [];
                            function searchNode(node) {
                                if (!node || node.isPasswordProtected) return;
                                if (node.relativePath && (node.name || '').toLowerCase().includes(query)) {
                                    folders.push({
                                        name: node.name,
                                        relativePath: node.relativePath,
                                        fullPath: node.fullPath || '',
                                        fileCount: node.files ? node.files.length : 0
                                    });
                                }
                                if (node.files && node.files.length > 0) {
                                    node.files.forEach(f => {
                                        if ((f.fileName || '').toLowerCase().includes(query)) {
                                            files.push(f);
                                        }
                                    });
                                }
                                if (node.subFolders && node.subFolders.length > 0) {
                                    node.subFolders.forEach(sub => searchNode(sub));
                                }
                            }
                            searchNode(this.defaultResponses.getFolderTree);
                            resData = { files, folders };
                        } else if (msg.action === 'getFolderFiles') {
                            if (Array.isArray(this.defaultResponses.getFolderFiles) && this.defaultResponses.getFolderFiles.length > 0) {
                                resData = this.defaultResponses.getFolderFiles;
                            } else {
                                const targetPath = (msg.payload && msg.payload.folderPath ? msg.payload.folderPath : '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '').toLowerCase();
                            const isRecursive = !!(msg.payload && msg.payload.recursive);
                            function findNode(n) {
                                if (!n) return null;
                                const nRel = (n.relativePath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '').toLowerCase();
                                if (nRel === targetPath) return n;
                                for (const sub of (n.subFolders || [])) {
                                    const found = findNode(sub);
                                    if (found) return found;
                                }
                                return null;
                            }
                            const target = findNode(this.defaultResponses.getFolderTree);
                            if (!target) {
                                resData = [];
                            } else if (!isRecursive) {
                                resData = target.files || [];
                            } else {
                                const acc = [];
                                function collect(n) {
                                    if (!n) return;
                                    if (n.files) acc.push(...n.files);
                                    for (const sub of (n.subFolders || [])) collect(sub);
                                }
                                collect(target);
                                resData = acc;
                            }
                        }
                        } else if (msg.action === 'browseFolder') {
                            const rawPath = (msg.payload && msg.payload.path ? msg.payload.path : '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '').toLowerCase();
                            function findBrowseNode(n) {
                                if (!n) return null;
                                const nRel = (n.relativePath || '').replace(/\\/g, '/').replace(/^\/+|\/+$/g, '').toLowerCase();
                                if (nRel === rawPath) return n;
                                for (const sub of (n.subFolders || [])) {
                                    const found = findBrowseNode(sub);
                                    if (found) return found;
                                }
                                return null;
                            }
                            const browseTarget = findBrowseNode(this.defaultResponses.getFolderTree);
                            if (browseTarget) {
                                if (browseTarget.isPasswordProtected && (!msg.payload || !msg.payload.password || msg.payload.password !== '1234')) {
                                    success = false;
                                    error = 'תיקייה זו מוגנת בסיסמה';
                                } else {
                                    resData = {
                                        currentPath: browseTarget.relativePath || '',
                                        isProtected: !!browseTarget.isPasswordProtected,
                                        folders: (browseTarget.subFolders || []).map(sf => ({
                                            name: sf.name,
                                            path: sf.relativePath,
                                            isProtected: !!sf.isPasswordProtected,
                                            subFolderCount: sf.subFolders ? sf.subFolders.length : 0
                                        })),
                                        files: (Array.isArray(this.defaultResponses.getFolderFiles) && this.defaultResponses.getFolderFiles.length > 0)
                                            ? this.defaultResponses.getFolderFiles
                                            : (browseTarget.files || [])
                                    };
                                }
                            } else if (this.defaultResponses.browseFolder) {
                                resData = this.defaultResponses.browseFolder;
                            } else {
                                resData = { currentPath: rawPath, folders: [], files: [], isProtected: false };
                            }
                        } else if (msg.action in this.defaultResponses) {
                            resData = this.defaultResponses[msg.action];
                        } else {
                            resData = { success: true };
                        }

                        window.chrome.webview._dispatchMessage({
                            id: msg.id,
                            success: success,
                            data: resData,
                            error: error
                        });
                    }, 5);
                },
                emitEvent: function(eventName, data) {
                    window.chrome.webview._dispatchMessage({
                        event: eventName,
                        data: data
                    });
                },
                setActionResponse: function(action, data) {
                    this.defaultResponses[action] = data;
                },
                getHistory: function(action) {
                    if (!action) return this.history;
                    return this.history.filter(h => h.action === action);
                }
            };

            // עטיפת AppDialog בבדיקות Playwright לסגירה אוטומטית (אלא אם הוגדר __testAppDialogInteractive)
            let _appDialog = null;
            Object.defineProperty(window, 'AppDialog', {
                configurable: true,
                enumerable: true,
                get: () => _appDialog,
                set: (val) => {
                    _appDialog = val;
                    if (val && typeof val.alert === 'function') {
                        const origAlert = val.alert;
                        val.alert = function(options) {
                            if (!window.__testAppDialogInteractive) {
                                return Promise.resolve();
                            }
                            return origAlert.call(this, options);
                        };
                    }
                    if (val && typeof val.confirm === 'function') {
                        const origConfirm = val.confirm;
                        val.confirm = function(options) {
                            if (!window.__testAppDialogInteractive) {
                                return Promise.resolve(true);
                            }
                            return origConfirm.call(this, options);
                        };
                    }
                }
            });
        })();
        """;
    }
}
