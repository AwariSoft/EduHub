document.querySelectorAll('[data-bulk-media]').forEach(form => {
    const input = form.querySelector('input[type=file]');
    const button = form.querySelector('button[type=submit]');
    const list = form.querySelector('[data-bulk-results]');
    const summary = form.querySelector('[data-bulk-status]');
    const refresh = form.querySelector('[data-bulk-refresh]');

    function upload(file, status, progress) {
        return new Promise(resolve => {
            const data = new FormData(form);
            data.set('video', file);
            const xhr = new XMLHttpRequest();
            xhr.open('POST', form.action);
            xhr.responseType = 'json';
            xhr.timeout = 7 * 60 * 1000;
            status.textContent = 'Uploading…';
            xhr.upload.onprogress = event => {
                if (event.lengthComputable) progress.value = event.loaded / event.total * 100;
            };
            xhr.upload.onload = () => {
                status.textContent = 'Processing…';
                progress.removeAttribute('value');
            };
            xhr.onload = () => resolve(xhr.status === 200 && xhr.response?.editUrl
                ? { link: xhr.response.editUrl }
                : { error: xhr.response?.message || 'Check your course permissions and retry.' });
            xhr.onerror = xhr.ontimeout = xhr.onabort = () =>
                resolve({ error: 'Connection ended. Check the curriculum before uploading this file again.' });
            xhr.send(data);
        });
    }

    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (window.ehBulkMediaBusy) return;
        const files = [...input.files];
        if (!files.length || files.length > 10) {
            summary.textContent = 'Choose between 1 and 10 video files.';
            return;
        }

        list.replaceChildren();
        refresh.hidden = true;
        window.ehBulkMediaBusy = true;
        input.disabled = true;
        button.disabled = true;
        let ready = 0;
        try {
            for (const [index, file] of files.entries()) {
                summary.textContent = 'Importing ' + (index + 1) + ' of ' + files.length + '…';
                const row = document.createElement('li');
                row.className = 'mb-2 text-break';
                const status = document.createElement('span');
                const progress = document.createElement('progress');
                progress.max = 100;
                progress.value = 0;
                progress.setAttribute('aria-label', 'Upload progress for ' + file.name);
                row.append(file.name + ' · ', status, document.createTextNode(' '), progress);
                list.append(row);
                const acceptable = /\.(mp4|mov|webm)$/i.test(file.name) && file.size >= 8 && file.size <= 100 * 1024 * 1024;
                const result = acceptable ? await upload(file, status, progress)
                    : { error: 'Choose an MP4, MOV or WebM file up to 100 MB.' };
                progress.remove();
                if (result.link) {
                    const link = document.createElement('a');
                    link.href = result.link;
                    link.textContent = 'Edit lesson';
                    status.replaceChildren('Ready · ', link);
                    ready++;
                } else status.textContent = 'Failed · ' + result.error;
            }
            summary.textContent = ready + ' of ' + files.length + ' videos ready.';
            refresh.hidden = ready === 0;
        } finally {
            window.ehBulkMediaBusy = false;
            input.disabled = false;
            input.value = '';
            button.disabled = false;
        }
    });
});
