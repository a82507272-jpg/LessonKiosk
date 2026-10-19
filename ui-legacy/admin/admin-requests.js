// ==========================================================================
// ADMIN REQUESTS - Pending Requests Management & Audio Player
// ==========================================================================

async function loadPendingRequests() {
    elAdminReqTbody.innerHTML = '<tr><td colspan="7" class="text-center text-muted">טוען בקשות...</td></tr>';
    try {
        const requests = await bridge.send('getPendingRequests');
        state.pendingRequests = requests || [];
        if (elBadgeReq) elBadgeReq.textContent = state.pendingRequests.length;
        renderPendingRequestsTable(state.pendingRequests);
    } catch (e) {
        elAdminReqTbody.innerHTML = `<tr><td colspan="7" class="text-center text-danger">שגיאה: ${escapeHtml(e.message)}</td></tr>`;
    }
}

function renderPendingRequestsTable(requests) {
    elAdminReqTbody.innerHTML = '';

    if (!requests || requests.length === 0) {
        elAdminReqTbody.innerHTML = '<tr><td colspan="7" class="text-center text-muted" style="padding: 30px;">אין בקשות ממתינות לאישור כרגע.</td></tr>';
        return;
    }

    requests.forEach(req => {
        const tr = document.createElement('tr');
        const d = new Date(req.submittedAt).toLocaleDateString('he-IL', {
            day: '2-digit', month: '2-digit', year: 'numeric',
            hour: '2-digit', minute: '2-digit'
        });
        const mb = (req.fileSizeBytes / (1024 * 1024)).toFixed(0);
        const lessonTitle = req.lessonName || req.originalFileName;
        const noteText = (req.note || '').trim();
        const noteHtml = noteText
            ? `<div class="req-note-wrapper" title="${escapeHtml(noteText)}">
                <span class="req-note-text">${escapeHtml(noteText)}</span>
                <button type="button" class="btn-view-note-lux" title="הצג הערה מלאה" data-id="${req.id}">🔍</button>
               </div>`
            : `<span class="text-muted" style="opacity: 0.4;">—</span>`;

        const isPlayingThis = state.activeAudioReq && state.activeAudioReq.id === req.id;
        const playBtnText = isPlayingThis ? (state.isPlayingAudio ? '⏸ השהייה' : '▶ המשך') : '▶ השמעה';
        const playBtnClass = isPlayingThis ? 'btn-play-req-lux is-playing' : 'btn-play-req-lux';
        if (isPlayingThis) tr.classList.add('req-row-playing');

        tr.innerHTML = `
            <td class="req-action-cell">
                <button class="${playBtnClass}" data-id="${req.id}" title="השמעת שיעור">${playBtnText}</button>
                <button class="btn-approve-lux" data-id="${req.id}">✓ אישור</button>
                <button class="btn-reject-lux" data-id="${req.id}">✕ דחייה</button>
            </td>
            <td style="direction: ltr; text-align: right;">${d}</td>
            <td>${mb} MB</td>
            <td>${escapeHtml(req.requestedTargetFolderPath || '(כללי)')}</td>
            <td class="req-note-cell">${noteHtml}</td>
            <td><strong>${escapeHtml(req.studentName)}</strong></td>
            <td>${escapeHtml(lessonTitle)}</td>
        `;

        tr.querySelector('.btn-play-req-lux').onclick = () => playRequestAudio(req);
        tr.querySelector('.btn-approve-lux').onclick = () => handleApproveRequest(req);
        tr.querySelector('.btn-reject-lux').onclick = () => handleRejectRequest(req);

        if (noteText) {
            const btnViewNote = tr.querySelector(`.btn-view-note-lux[data-id="${req.id}"]`);
            const noteWrapper = tr.querySelector('.req-note-wrapper');
            const openNoteDialog = () => {
                showDialog({
                    title: `הערת בקשה - ${lessonTitle}`,
                    message: `מאת: ${req.studentName}\nמועד: ${d}\nיעד מבוקש: ${req.requestedTargetFolderPath || '(כללי)'}\n\nהערת המבקש:\n${noteText}`,
                    type: 'info'
                });
            };
            if (btnViewNote) {
                btnViewNote.onclick = (e) => {
                    e.stopPropagation();
                    openNoteDialog();
                };
            }
            if (noteWrapper) {
                noteWrapper.onclick = () => openNoteDialog();
            }
        }

        elAdminReqTbody.appendChild(tr);
    });
}

async function handleApproveRequest(req) {
    const lessonTitle = req.lessonName || req.originalFileName;
    const confirmed = await showConfirm({
        title: 'אישור בקשת שיעור',
        message: `האם לאשר את שיעור '${lessonTitle}' מאת ${req.studentName}?`,
        confirmText: 'אשר שיעור',
        cancelText: 'ביטול',
        type: 'question'
    });
    if (!confirmed) return;

    try {
        await bridge.send('approveRequest', { requestId: req.id });
        if (state.activeAudioReq && state.activeAudioReq.id === req.id) {
            stopAndCloseAudioPlayer();
        }
        await showDialog({ title: 'אישור שיעור', message: 'השיעור אושר והועבר בהצלחה למאגר!', type: 'success' });
        await loadPendingRequests();
    } catch (e) {
        await showDialog({ title: 'שגיאה באישור', message: `שגיאה באישור: ${e.message}`, type: 'error' });
    }
}

async function handleRejectRequest(req) {
    const lessonTitle = req.lessonName || req.originalFileName;
    const confirmed = await showConfirm({
        title: 'דחיית בקשת שיעור',
        message: `האם לדחות את בקשת השיעור '${lessonTitle}'?`,
        confirmText: 'דחה בקשה',
        cancelText: 'ביטול',
        isDestructive: true
    });
    if (!confirmed) return;

    try {
        await bridge.send('rejectRequest', { requestId: req.id });
        if (state.activeAudioReq && state.activeAudioReq.id === req.id) {
            stopAndCloseAudioPlayer();
        }
        await loadPendingRequests();
    } catch (e) {
        await showDialog({ title: 'שגיאה בדחייה', message: `שגיאה בדחייה: ${e.message}`, type: 'error' });
    }
}

// --------------------------------------------------------------------------
// Audio Player Logic
// --------------------------------------------------------------------------
function initAudioPlayer() {
    if (!elReqAudio) return;

    if (elBtnPlayerToggle) elBtnPlayerToggle.onclick = () => toggleAudioPlay();
    if (elBtnPlayerSkipBack) elBtnPlayerSkipBack.onclick = () => skipAudio(-15);
    if (elBtnPlayerSkipForward) elBtnPlayerSkipForward.onclick = () => skipAudio(15);
    if (elBtnPlayerSpeed) elBtnPlayerSpeed.onclick = () => cycleAudioSpeed();
    if (elBtnPlayerClose) elBtnPlayerClose.onclick = () => stopAndCloseAudioPlayer();

    if (elBtnPlayerApprove) {
        elBtnPlayerApprove.onclick = () => {
            if (state.activeAudioReq) handleApproveRequest(state.activeAudioReq);
        };
    }
    if (elBtnPlayerReject) {
        elBtnPlayerReject.onclick = () => {
            if (state.activeAudioReq) handleRejectRequest(state.activeAudioReq);
        };
    }

    if (elReqPlayerScrubber) {
        elReqPlayerScrubber.oninput = () => {
            state.isScrubbing = true;
            if (elReqAudio.duration) {
                const seekTime = (elReqPlayerScrubber.value / 100) * elReqAudio.duration;
                if (elReqPlayerCurrentTime) elReqPlayerCurrentTime.textContent = formatPlayerTime(seekTime);
            }
        };

        elReqPlayerScrubber.onchange = () => {
            if (elReqAudio.duration) {
                const seekTime = (elReqPlayerScrubber.value / 100) * elReqAudio.duration;
                elReqAudio.currentTime = seekTime;
            }
            state.isScrubbing = false;
        };
    }

    if (elReqPlayerVolume) {
        elReqPlayerVolume.oninput = () => {
            elReqAudio.volume = parseFloat(elReqPlayerVolume.value);
            elReqAudio.muted = (elReqAudio.volume === 0);
            updateVolumeIcon();
        };
    }

    if (elBtnPlayerMute) {
        elBtnPlayerMute.onclick = () => {
            elReqAudio.muted = !elReqAudio.muted;
            updateVolumeIcon();
        };
    }

    elReqAudio.onplay = () => {
        state.isPlayingAudio = true;
        if (elBtnPlayerToggle) {
            elBtnPlayerToggle.textContent = '⏸';
            elBtnPlayerToggle.title = 'השהה שיעור';
        }
        if (elReqPlayerSoundwave) elReqPlayerSoundwave.classList.add('playing');
        updateTablePlayButtons();
    };

    elReqAudio.onpause = () => {
        state.isPlayingAudio = false;
        if (elBtnPlayerToggle) {
            elBtnPlayerToggle.textContent = '▶';
            elBtnPlayerToggle.title = 'המשך השמעה';
        }
        if (elReqPlayerSoundwave) elReqPlayerSoundwave.classList.remove('playing');
        updateTablePlayButtons();
    };

    elReqAudio.ontimeupdate = () => {
        if (!state.isScrubbing && elReqAudio.duration) {
            if (elReqPlayerCurrentTime) elReqPlayerCurrentTime.textContent = formatPlayerTime(elReqAudio.currentTime);
            if (elReqPlayerScrubber) elReqPlayerScrubber.value = (elReqAudio.currentTime / elReqAudio.duration) * 100;
        }
    };

    elReqAudio.onloadedmetadata = () => {
        if (elReqPlayerDuration) elReqPlayerDuration.textContent = formatPlayerTime(elReqAudio.duration);
        if (elReqPlayerCurrentTime) elReqPlayerCurrentTime.textContent = '00:00';
        if (elReqPlayerScrubber) elReqPlayerScrubber.value = 0;
    };

    elReqAudio.onended = () => {
        state.isPlayingAudio = false;
        if (elBtnPlayerToggle) {
            elBtnPlayerToggle.textContent = '▶';
            if (elReqPlayerSoundwave) elReqPlayerSoundwave.classList.remove('playing');
            if (elReqPlayerScrubber) elReqPlayerScrubber.value = 0;
            if (elReqPlayerCurrentTime) elReqPlayerCurrentTime.textContent = '00:00';
            updateTablePlayButtons();
        }
    };

    elReqAudio.onerror = () => {
        state.isPlayingAudio = false;
        if (elBtnPlayerToggle) elBtnPlayerToggle.textContent = '▶';
        if (elReqPlayerSoundwave) elReqPlayerSoundwave.classList.remove('playing');
        updateTablePlayButtons();
        showDialog({
            title: 'שגיאה בהשמעת שיעור',
            message: 'לא ניתן לנגן את קובץ השמע. ייתכן שהקובץ אינו נתמך בדפדפן (כגון WMA) או שהקובץ חסר.',
            type: 'error'
        });
    };
}

function updateVolumeIcon() {
    if (!elBtnPlayerMute || !elReqAudio) return;
    if (elReqAudio.muted || elReqAudio.volume === 0) {
        elBtnPlayerMute.textContent = '🔇';
    } else if (elReqAudio.volume < 0.5) {
        elBtnPlayerMute.textContent = '🔉';
    } else {
        elBtnPlayerMute.textContent = '🔊';
    }
}

function formatPlayerTime(seconds) {
    if (isNaN(seconds) || seconds < 0) return '00:00';
    const totalSecs = Math.floor(seconds);
    const s = totalSecs % 60;
    const m = Math.floor((totalSecs / 60) % 60);
    const h = Math.floor(totalSecs / 3600);
    const pad = n => String(n).padStart(2, '0');
    if (h > 0) {
        return `${pad(h)}:${pad(m)}:${pad(s)}`;
    }
    return `${pad(m)}:${pad(s)}`;
}

function playRequestAudio(req) {
    if (!elReqAudio) return;

    if (state.activeAudioReq && state.activeAudioReq.id === req.id) {
        toggleAudioPlay();
        return;
    }

    state.activeAudioReq = req;

    const lessonTitle = req.lessonName || req.originalFileName || 'שיעור';
    if (elReqPlayerTitle) elReqPlayerTitle.textContent = lessonTitle;
    if (elReqPlayerSubtitle) elReqPlayerSubtitle.textContent = `מאת: ${req.studentName || 'לא צוין'}`;

    let audioUrl = req.audioUrl;
    if (!audioUrl && req.pendingFilePath) {
        const fileName = req.pendingFilePath.split(/[\\/]/).pop();
        audioUrl = `https://media.kiosk/${encodeURIComponent(fileName)}`;
    }

    if (!audioUrl) {
        showDialog({ title: 'שגיאה בהשמעה', message: 'נתיב קובץ השמע אינו זמין עבור בקשה זו.', type: 'error' });
        return;
    }

    elReqAudio.src = audioUrl;
    const spd = state.audioPlaybackSpeeds[state.audioPlaybackSpeedIndex] || 1.0;
    elReqAudio.playbackRate = spd;

    if (elReqPlayerDock) elReqPlayerDock.classList.remove('hidden');

    const tableWrapper = document.querySelector('.requests-table-wrapper');
    if (tableWrapper) tableWrapper.style.paddingBottom = '110px';

    elReqAudio.play().catch(e => {
        console.warn('Audio playback error/interrupted:', e);
    });

    updateTablePlayButtons();
}

function toggleAudioPlay() {
    if (!elReqAudio || !elReqAudio.src) return;
    if (elReqAudio.paused) {
        elReqAudio.play().catch(e => console.warn('Play interrupted:', e));
    } else {
        elReqAudio.pause();
    }
}

function skipAudio(seconds) {
    if (!elReqAudio || !elReqAudio.src) return;
    const newTime = Math.max(0, Math.min(elReqAudio.duration || 0, elReqAudio.currentTime + seconds));
    elReqAudio.currentTime = newTime;
}

function cycleAudioSpeed() {
    state.audioPlaybackSpeedIndex = (state.audioPlaybackSpeedIndex + 1) % state.audioPlaybackSpeeds.length;
    const spd = state.audioPlaybackSpeeds[state.audioPlaybackSpeedIndex];
    if (elReqAudio) elReqAudio.playbackRate = spd;
    if (elBtnPlayerSpeed) elBtnPlayerSpeed.textContent = `${spd.toFixed(spd % 1 === 0 ? 1 : 2)}x`;
}

function stopAndCloseAudioPlayer() {
    if (elReqAudio) {
        elReqAudio.pause();
        elReqAudio.removeAttribute('src');
        elReqAudio.load();
    }
    state.activeAudioReq = null;
    state.isPlayingAudio = false;
    if (elReqPlayerDock) elReqPlayerDock.classList.add('hidden');
    if (elReqPlayerSoundwave) elReqPlayerSoundwave.classList.remove('playing');
    const tableWrapper = document.querySelector('.requests-table-wrapper');
    if (tableWrapper) tableWrapper.style.paddingBottom = '';
    updateTablePlayButtons();
}

function updateTablePlayButtons() {
    const playButtons = document.querySelectorAll('.btn-play-req-lux');
    playButtons.forEach(btn => {
        const reqId = btn.getAttribute('data-id');
        const row = btn.closest('tr');
        if (state.activeAudioReq && state.activeAudioReq.id === reqId) {
            btn.classList.add('is-playing');
            if (row) row.classList.add('req-row-playing');
            btn.textContent = state.isPlayingAudio ? '⏸ השהייה' : '▶ המשך';
            btn.title = state.isPlayingAudio ? 'השהה השמעה' : 'המשך השמעה';
        } else {
            btn.classList.remove('is-playing');
            if (row) row.classList.remove('req-row-playing');
            btn.textContent = '▶ השמעה';
            btn.title = 'השמעת שיעור';
        }
    });
}
