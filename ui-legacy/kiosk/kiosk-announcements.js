// ==========================================================================
// KIOSK ANNOUNCEMENTS - System Announcement / Notification Area (Idle Screen)
// ==========================================================================

function renderIdleAnnouncement(config) {
    const card = document.getElementById('idle-announcement-card');
    const titleEl = document.getElementById('idle-announcement-title');
    const contentEl = document.getElementById('idle-announcement-content');
    const trackEl = document.getElementById('idle-announcement-track');
    const viewportEl = document.getElementById('idle-announcement-viewport');

    if (!card || !contentEl || !trackEl || !viewportEl) return;

    stopAnnouncementTicker();

    const isEnabled = (config.idleAnnouncementEnabled ?? config.IdleAnnouncementEnabled) === true;
    const title = config.idleAnnouncementTitle ?? config.IdleAnnouncementTitle ?? 'הודעת מערכת';
    const type = config.idleAnnouncementType ?? config.IdleAnnouncementType ?? 'none';
    const rawContent = config.idleAnnouncementContent ?? config.IdleAnnouncementContent ?? '';
    const autoScroll = (config.idleAnnouncementAutoScroll ?? config.IdleAnnouncementAutoScroll) !== false;
    const scrollSpeed = parseInt(config.idleAnnouncementScrollSpeed ?? config.IdleAnnouncementScrollSpeed ?? 25, 10) || 25;

    if (!isEnabled || !rawContent || type === 'none') {
        card.style.display = 'none';
        return;
    }

    card.style.display = 'block';
    if (titleEl) titleEl.textContent = title;

    // הרכבת התוכן
    trackEl.style.transform = 'translateY(0px)';
    trackEl.innerHTML = '';
    contentEl.innerHTML = '';

    if (type === 'image') {
        contentEl.innerHTML = `<div class="idle-announcement-img-wrap"><img src="${rawContent}" class="idle-announcement-img" alt="הודעת מערכת"></div>`;
        const img = contentEl.querySelector('img');
        if (img && !img.complete) {
            img.onload = () => setupAnnouncementTicker();
        }
    } else {
        contentEl.innerHTML = rawContent;
    }

    trackEl.appendChild(contentEl);

    state.announcementConfig = {
        autoScroll,
        scrollSpeed,
        loopHeight: 0,
        currentOffset: 0
    };

    // השהיה קצרה לוודא שה-DOM רונדר ומדד גובה מדויק
    setTimeout(() => {
        setupAnnouncementTicker();
    }, 120);
}

function setupAnnouncementTicker() {
    const viewportEl = document.getElementById('idle-announcement-viewport');
    const trackEl = document.getElementById('idle-announcement-track');
    const contentEl = document.getElementById('idle-announcement-content');

    if (!viewportEl || !trackEl || !contentEl || !state.announcementConfig) return;

    stopAnnouncementTicker();

    // הסרת שיבוטים קודמים אם היו
    const existingClone = document.getElementById('idle-announcement-content-clone');
    if (existingClone) existingClone.remove();
    const existingSpacer = trackEl.querySelector('.idle-announcement-spacer');
    if (existingSpacer) existingSpacer.remove();

    trackEl.style.transform = 'translateY(0px)';
    state.announcementConfig.currentOffset = 0;

    const contentHeight = contentEl.offsetHeight;
    const viewportHeight = viewportEl.clientHeight;

    // לולאה רציפה מופעלת רק אם גובה התוכן ארוך מגובה שטח התצוגה
    if (contentHeight > viewportHeight && state.announcementConfig.autoScroll) {
        // הוספת שטח ריק ומייד לאחריו שיבוט של התוכן ליצירת לולאה רציפה ללא קפיצות
        const spacer = document.createElement('div');
        spacer.className = 'idle-announcement-spacer';
        spacer.style.height = '60px'; // שטח ריק בין סוף ההודעה לתחילתה מחדש
        trackEl.appendChild(spacer);

        const clone = contentEl.cloneNode(true);
        clone.id = 'idle-announcement-content-clone';
        clone.setAttribute('aria-hidden', 'true');
        trackEl.appendChild(clone);

        state.announcementConfig.loopHeight = contentHeight + 60;

        // חיבור אירועי השהיה בריחוף עכבר ומגע במסך
        if (!viewportEl._announcementEventsAttached) {
            viewportEl.addEventListener('mouseenter', () => { state.announcementPaused = true; });
            viewportEl.addEventListener('mouseleave', () => { state.announcementPaused = false; });
            viewportEl.addEventListener('touchstart', () => { state.announcementPaused = true; }, { passive: true });
            viewportEl.addEventListener('touchend', () => { state.announcementPaused = false; });
            viewportEl._announcementEventsAttached = true;
        }

        if (state.currentView === 'idle') {
            startAnnouncementTicker();
        }
    }
}

function startAnnouncementTicker() {
    stopAnnouncementTicker();

    const trackEl = document.getElementById('idle-announcement-track');
    if (!trackEl || !state.announcementConfig || !state.announcementConfig.loopHeight) return;

    let lastTime = performance.now();

    function step(now) {
        const dt = (now - lastTime) / 1000;
        lastTime = now;

        if (!state.announcementPaused && dt > 0 && dt < 1) {
            state.announcementConfig.currentOffset += state.announcementConfig.scrollSpeed * dt;
            if (state.announcementConfig.currentOffset >= state.announcementConfig.loopHeight) {
                state.announcementConfig.currentOffset -= state.announcementConfig.loopHeight;
            }
            trackEl.style.transform = `translateY(-${state.announcementConfig.currentOffset.toFixed(2)}px)`;
        }

        state.announcementAnimId = requestAnimationFrame(step);
    }

    state.announcementAnimId = requestAnimationFrame(step);
}

function stopAnnouncementTicker() {
    if (state.announcementAnimId) {
        cancelAnimationFrame(state.announcementAnimId);
        state.announcementAnimId = null;
    }
}
