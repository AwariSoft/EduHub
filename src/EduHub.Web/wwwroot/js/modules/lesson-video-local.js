(() => {
  const editor = document.getElementById('lesson-editor');
  const combined = document.getElementById('lesson-duration-combined'), duration = document.getElementById('lesson-duration');
  const fields = document.getElementById('lesson-duration-fields');
  if (editor && combined && duration && fields) {
    const minutes = fields.querySelector('[name="DurationMinutes"]'), seconds = fields.querySelector('[name="DurationSeconds"]');
    if (minutes && seconds && /^\d+$/.test(minutes.value) && /^\d+$/.test(seconds.value)) {
      duration.value = minutes.value.padStart(2,'0') + ':' + seconds.value.padStart(2,'0');
      combined.hidden = false; fields.hidden = true; minutes.required = false; seconds.required = false; duration.required = true;
      function sync() {
        const m = /^(\d{1,3}):([0-5]\d)$/.exec(duration.value);
        const valid = m && Number(m[1]) <= 720;
        duration.setCustomValidity(valid ? '' : 'Enter minutes (0–720) and seconds (00–59), e.g. 04:20.');
        if (valid) { minutes.value = Number(m[1]); seconds.value = Number(m[2]); }
      }
      duration.addEventListener('input', sync); sync();
      editor.addEventListener('submit', e => { sync(); if (!duration.reportValidity() || window.ehMediaBusy) e.preventDefault(); });
    }
  }
  editor?.addEventListener('submit', e => { if (window.ehMediaBusy) e.preventDefault(); });
  const form = document.getElementById('lesson-video-upload');
  if (!form) return;
  const input = document.getElementById('lesson-video-file'), drop = document.getElementById('lesson-video-drop');
  const preview = document.getElementById('lesson-video-local'), name = document.getElementById('lesson-video-name');
  const status = document.getElementById('lesson-video-status'), progress = document.getElementById('lesson-video-progress');
  const submit = document.getElementById('lesson-video-submit');
  const replace = document.getElementById('lesson-video-replace'), cancel = document.getElementById('lesson-video-cancel');
  const remove = document.getElementById('lesson-video-remove-button');
  let url, busy = false;
  replace?.addEventListener('click', () => { if (!window.ehMediaBusy) { drop.hidden = false; input.focus(); } });
  cancel.addEventListener('click', () => { if (!window.ehMediaBusy) { input.value = ''; select(); if (replace) drop.hidden = true; } });
  function select() {
    if (url) URL.revokeObjectURL(url);
    preview.pause(); preview.hidden = true; preview.removeAttribute('src'); preview.load(); submit.disabled = true; submit.hidden = true; cancel.hidden = true; name.textContent = ''; status.textContent = '';
    const file = input.files[0]; if (!file) return;
    if (!/\.(mp4|mov|webm)$/i.test(file.name) || file.size > 100 * 1024 * 1024 || file.size < 8) { status.textContent = 'Select a valid video up to 100 MB.'; input.value = ''; return; }
    name.textContent = file.name; status.textContent = ''; url = URL.createObjectURL(file); preview.src = url; preview.hidden = false; submit.disabled = false; submit.hidden = false; cancel.hidden = false;
  }
  input.addEventListener('change', select);
  for (const event of ['dragover','drop']) drop.addEventListener(event, e => e.preventDefault());
  drop.addEventListener('dragover', () => { if (!window.ehMediaBusy) drop.classList.add('is-dragover'); });
  drop.addEventListener('dragleave', () => drop.classList.remove('is-dragover'));
  drop.addEventListener('drop', e => { drop.classList.remove('is-dragover'); if (window.ehMediaBusy || e.dataTransfer.files.length !== 1) return; input.files = e.dataTransfer.files; select(); });
  form.addEventListener('submit', e => {
    e.preventDefault(); if (window.ehMediaBusy || !input.files.length) return;
    if (!window.confirm('Upload the video now? Unsaved lesson information will be lost when the page reloads.')) return;
    const data = new FormData(form); busy = true; window.ehMediaBusy = true; for (const el of [submit,input,replace,cancel,remove]) if (el) el.disabled = true; progress.hidden = false; progress.value = 0;
    status.textContent = 'Uploading…';
    const xhr = new XMLHttpRequest(); xhr.open('POST', form.action); xhr.responseType = 'json';
    xhr.upload.onprogress = e => { if (e.lengthComputable) progress.value = Math.round(e.loaded / e.total * 100); };
    xhr.upload.onload = () => { status.textContent = 'Processing video…'; progress.removeAttribute('value'); };
    function failed(message) { busy = false; window.ehMediaBusy = false; for (const el of [submit,input,replace,cancel,remove]) if (el) el.disabled = false; progress.hidden = true; status.textContent = message; }
    xhr.onload = () => { if (xhr.status === 200 && xhr.response?.message) { status.textContent = xhr.response.message; location.reload(); } else failed(xhr.response?.message || 'Upload failed. Reload the editor and retry.'); };
    xhr.onerror = () => failed('Connection failed. Try again.'); xhr.onabort = () => failed('Upload cancelled.'); xhr.send(data);
  });
  document.getElementById('lesson-video-remove')?.addEventListener('submit', e => { if (window.ehMediaBusy || !confirm('Remove the saved video? Unsaved lesson changes will be lost.')) e.preventDefault(); });
  window.addEventListener('pagehide', () => { if (url) URL.revokeObjectURL(url); });
})();
