(() => {
    if (location.hash === '#notes') {
        bootstrap.Tab.getOrCreateInstance(document.querySelector('[href="#notes"]')).show();
    }
    const video = document.querySelector('#learning-video');
    if (!video) return;
    const player = videojs(video, { playbackRates: [0.75, 1, 1.25, 1.5, 2] });
    const form = document.querySelector('#learning-progress');
    const status = document.querySelector('#playback-status');
    const resume = Number(video.dataset.position);
    let queue = Promise.resolve();
    let lastSent = 0;
    let ready = false;

    function record(start = false, manual = false) {
        if (!ready || !Number.isFinite(player.currentTime())) {
            if (manual) status.textContent = 'Load the video before checking completion.';
            return;
        }
        const data = new URLSearchParams(new FormData(form));
        data.set('position', Math.floor(player.currentTime()));
        data.set('start', String(start));
        lastSent = Date.now();
        queue = queue.then(async () => {
            const response = await fetch(form.action, { method: 'POST', body: data, keepalive: true });
            if (!response.ok || response.redirected) throw new Error();
            const result = await response.json();
            const changed = Number(document.querySelector('#course-progress').value) !== result.percent;
            document.querySelector('#course-progress').value = result.percent;
            document.querySelector('#course-percent').textContent = result.percent + '%';
            if (result.complete) {
                const icon = document.querySelector('.learning-section [aria-current] i');
                if (icon) {
                    icon.classList.replace('fa-circle-play', 'fa-circle-check');
                    icon.setAttribute('aria-label', 'Completed');
                }
                const button = document.querySelector('#check-lesson-completion');
                if (button) {
                    button.disabled = true;
                    button.textContent = 'Completed ✓';
                    button.classList.replace('btn-primary', 'btn-outline-secondary');
                }
            }
            status.textContent = result.complete ? 'Lesson completed.' : manual ? 'Keep watching to meet the validated completion requirement.' : 'Progress saved.';
            if (changed && result.percent === 100) {
                const completion = document.querySelector('#learning-completion');
                if (completion && completion.hidden) {
                    // The initially rendered eligibility message may be stale. Refresh to read server completion and quiz state.
                    completion.hidden = false;
                    for (const child of completion.children) child.hidden = child.id !== 'completion-refresh';
                }
            }
            if (changed && document.querySelector('[data-quiz] button:disabled')) {
                const availability = await fetch(form.dataset.availability);
                if (availability.ok) {
                    for (const quiz of await availability.json()) {
                        const card = document.querySelector('[data-quiz="' + quiz.id + '"]');
                        if (card && quiz.unlocked) {
                            card.querySelector('button').disabled = false;
                            const finalButton = document.querySelector('[data-final-quiz-action="' + quiz.id + '"]');
                            if (finalButton) finalButton.disabled = false;
                            card.querySelector('[data-unlock-hint]')?.remove();
                        }
                    }
                }
            }
        }).catch(() => { status.textContent = 'Progress could not be saved. Check your connection and sign-in.'; });
    }

    player.one('loadedmetadata', () => {
        if (resume > 0 && resume < player.duration()) player.currentTime(resume);
        ready = true;
        status.textContent = '';
    });
    document.querySelector('#check-lesson-completion')?.addEventListener('click', () => record(true, true));
    player.on('playing', () => record(true));
    player.on('seeked', () => record(true));
    player.on('timeupdate', () => {
        if (!player.paused() && !player.seeking() && Date.now() - lastSent >= 5000) record();
    });
    player.on('pause', () => record());
    player.on('ended', () => record());
    player.on('error', () => { status.textContent = 'Video could not be loaded. Refresh to request a new playback link.'; });
    window.addEventListener('pagehide', () => record());
    document.querySelector('#new-note').addEventListener('submit', event => {
        if (ready) event.currentTarget.elements.position.value = Math.floor(player.currentTime());
    });
})();
