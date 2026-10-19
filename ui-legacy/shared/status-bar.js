/**
 * ==========================================================================
 * SHMA'ATA KIOSK - STATUS BAR / LIVE CLOCK UTILITY
 * Shared component for live clock & full Hebrew date in bottom status bar
 * ==========================================================================
 */

(function () {
    /**
     * Converts a number to traditional Hebrew letters (Gematriya) with Gershayim.
     * E.g.: 4 -> ד', 15 -> ט"ו, 16 -> ט"ז, 787 -> תשפ"ז.
     */
    function toHebrewGematriya(num) {
        if (!num || num <= 0) return '';

        const tensAndUnits = num % 100;
        let special = '';
        let rem = num;

        if (tensAndUnits === 15) {
            special = 'טו';
            rem = Math.floor(num / 100) * 100;
        } else if (tensAndUnits === 16) {
            special = 'טז';
            rem = Math.floor(num / 100) * 100;
        }

        const values = [
            [400, 'ת'], [300, 'ש'], [200, 'ר'], [100, 'ק'],
            [90, 'צ'], [80, 'פ'], [70, 'ע'], [60, 'ס'], [50, 'נ'],
            [40, 'מ'], [30, 'ל'], [20, 'כ'], [10, 'י'],
            [9, 'ט'], [8, 'ח'], [7, 'ז'], [6, 'ו'], [5, 'ה'],
            [4, 'ד'], [3, 'ג'], [2, 'ב'], [1, 'א']
        ];

        let letters = '';
        for (const [val, char] of values) {
            while (rem >= val) {
                letters += char;
                rem -= val;
            }
        }

        letters += special;

        if (letters.length === 1) {
            return letters + "'";
        } else if (letters.length > 1) {
            return letters.slice(0, -1) + '"' + letters.slice(-1);
        }
        return letters;
    }

    /**
     * Formats a Date object as a full Hebrew date in Hebrew letters only.
     * E.g.: "ד' תשרי תשפ"ז"
     */
    function formatFullHebrewDate(date = new Date()) {
        try {
            const formatter = new Intl.DateTimeFormat('he-IL-u-ca-hebrew', {
                day: 'numeric',
                month: 'long',
                year: 'numeric'
            });
            const parts = formatter.formatToParts(date);
            let day = 0, month = '', year = 0;
            for (const p of parts) {
                if (p.type === 'day') day = parseInt(p.value, 10);
                if (p.type === 'month') month = p.value;
                if (p.type === 'year') year = parseInt(p.value, 10);
            }

            const dayHeb = toHebrewGematriya(day);
            const yearHeb = toHebrewGematriya(year % 1000);

            if (dayHeb && month && yearHeb) {
                return `${dayHeb} ${month} ${yearHeb}`;
            }
        } catch (err) {
            console.warn('Could not format Hebrew date with Intl:', err);
        }
        return '';
    }

    /**
     * Updates OS version and machine name from backend system info.
     */
    async function refreshSystemInfo() {
        const elOs = document.getElementById('stat-os-version') || document.getElementById('admin-stat-os-version');
        const elMachine = document.getElementById('stat-machine-name') || document.getElementById('admin-stat-machine-name');
        const elAppVer = document.getElementById('stat-app-version') || document.getElementById('admin-stat-app-version');

        if (window.bridge && typeof window.bridge.send === 'function') {
            try {
                const info = await window.bridge.send('getSystemInfo');
                if (info) {
                    if (elOs && info.osVersion) {
                        elOs.textContent = info.osVersion;
                    }
                    if (elMachine && info.machineName) {
                        elMachine.textContent = info.machineName;
                    }
                    if (elAppVer && info.appVersion) {
                        elAppVer.textContent = `גרסה: ${info.appVersion}`;
                    }
                }
            } catch (err) {
                console.warn('Could not fetch real system info:', err);
            }
        }
    }

    /**
     * Initializes a live digital clock, date display, and system info in the status bar.
     * @param {string|HTMLElement} clockTarget - ID string or DOM element for time display (HH:MM)
     * @param {string|HTMLElement} dateTarget - ID string or DOM element for date display
     * @returns {number} - Interval ID for cleanup if needed
     */
    function initStatusBar(clockTarget, dateTarget) {
        const resolveEl = (target) => {
            if (!target) return null;
            if (typeof target === 'string') return document.getElementById(target);
            if (target instanceof HTMLElement) return target;
            return null;
        };

        const clockEl = resolveEl(clockTarget);
        const dateEl = resolveEl(dateTarget);

        const updateTime = () => {
            const now = new Date();
            const hours = String(now.getHours()).padStart(2, '0');
            const minutes = String(now.getMinutes()).padStart(2, '0');
            if (clockEl) {
                clockEl.textContent = `${hours}:${minutes}`;
            }

            if (dateEl) {
                const hebrewDate = formatFullHebrewDate(now);
                if (hebrewDate) {
                    dateEl.textContent = hebrewDate;
                } else {
                    const day = String(now.getDate()).padStart(2, '0');
                    const month = String(now.getMonth() + 1).padStart(2, '0');
                    const year = now.getFullYear();
                    dateEl.textContent = `${day}/${month}/${year}`;
                }
                const gregDay = String(now.getDate()).padStart(2, '0');
                const gregMonth = String(now.getMonth() + 1).padStart(2, '0');
                dateEl.title = `${gregDay}/${gregMonth}/${now.getFullYear()}`;
            }
        };

        updateTime();
        const intervalId = setInterval(updateTime, 1000);

        // שליפת פרטי מערכת אמיתיים (שם מחשב וגרסת Windows)
        refreshSystemInfo();

        return intervalId;
    }

    window.initStatusBar = initStatusBar;
    window.refreshStatusBarSystemInfo = refreshSystemInfo;
    window.formatFullHebrewDate = formatFullHebrewDate;
})();
