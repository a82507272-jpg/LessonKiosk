/**
 * Mock Handler ייעודי עבור פיתוח ובדיקה מקומית בדפדפן רגיל (ללא WebView2 / C# Host).
 * קובץ זה מבודד לחלוטין מקוד הפרודקשן של ה-Bridge.
 */
(() => {
    if (typeof window !== 'undefined' && (!window.chrome || !window.chrome.webview)) {
        window.__webBridgeMockHandler = function(action, payload) {
            console.log(`[Browser Mock Handler] פעולה '${action}':`, payload);
            return new Promise((resolve) => {
                setTimeout(() => {
                    if (action === 'getConnectedDrives') {
                        resolve([{
                            driveLetter: 'E:\\',
                            volumeLabel: 'SanDisk 32GB',
                            totalSizeBytes: 32000000000,
                            totalFreeSpaceBytes: 15400000000,
                            availableFreeSpaceBytes: 15400000000,
                            displayName: 'SanDisk 32GB (E:) - 14.3 GB פנוי מתוך 29.8 GB'
                        }]);
                    } else if (action === 'getFolderTree') {
                        resolve({
                            name: 'ראשי',
                            relativePath: '',
                            isPasswordProtected: false,
                            subFolders: [
                                {
                                    name: 'פסנתר',
                                    relativePath: 'פסנתר',
                                    isPasswordProtected: false,
                                    subFolders: [],
                                    files: [{ fileName: '01-שיעור-ראשון.mp3', relativePath: 'פסנתר/01-שיעור-ראשון.mp3', sizeBytes: 12500000, formattedSize: '11.9 MB' }]
                                },
                                {
                                    name: 'גיטרה',
                                    relativePath: 'גיטרה',
                                    isPasswordProtected: true,
                                    subFolders: [],
                                    files: []
                                }
                            ],
                            files: []
                        });
                    } else if (action === 'verifyAdminPassword') {
                        resolve({ isValid: true });
                    } else {
                        resolve({ success: true });
                    }
                }, 80);
            });
        };
    }
})();
