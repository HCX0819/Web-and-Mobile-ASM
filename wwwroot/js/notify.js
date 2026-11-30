// AF-10: real-time notifications with sound, pushed from NotificationHub.
(function () {
    if (!window.signalR) return;

    function beep() {
        try {
            const ctx = new (window.AudioContext || window.webkitAudioContext)();
            [880, 1320].forEach((freq, i) => {
                const osc = ctx.createOscillator(), gain = ctx.createGain();
                osc.type = 'sine';
                osc.frequency.value = freq;
                gain.gain.setValueAtTime(0.0001, ctx.currentTime + i * 0.15);
                gain.gain.exponentialRampToValueAtTime(0.25, ctx.currentTime + i * 0.15 + 0.02);
                gain.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + i * 0.15 + 0.14);
                osc.connect(gain).connect(ctx.destination);
                osc.start(ctx.currentTime + i * 0.15);
                osc.stop(ctx.currentTime + i * 0.15 + 0.15);
            });
        } catch { /* browser blocked audio */ }
    }

    window.showToast = function (title, text, url) {
        const area = document.getElementById('toastArea');
        if (!area) return;
        const el = document.createElement('div');
        el.className = 'toast align-items-start border-0 shadow';
        el.setAttribute('role', 'alert');
        el.innerHTML = `
            <div class="toast-header"><i class="bi bi-bell-fill text-primary me-2"></i><strong class="me-auto"></strong>
              <small>just now</small><button type="button" class="btn-close" data-bs-dismiss="toast"></button></div>
            <div class="toast-body"><div class="msg"></div></div>`;
        el.querySelector('strong').textContent = title;
        el.querySelector('.msg').textContent = text;
        if (url) {
            const a = document.createElement('a');
            a.href = url; a.className = 'btn btn-sm btn-primary mt-2'; a.textContent = 'View';
            el.querySelector('.toast-body').appendChild(a);
        }
        area.appendChild(el);
        new bootstrap.Toast(el, { delay: 8000 }).show();
        el.addEventListener('hidden.bs.toast', () => el.remove());
    };

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/notify')
        .withAutomaticReconnect()
        .build();

    connection.on('notify', n => {
        beep();
        window.showToast(n.title, n.text, n.url);
        document.dispatchEvent(new CustomEvent('cc:notify', { detail: n }));
    });

    connection.start().catch(err => console.warn('Notifications unavailable', err));
})();
