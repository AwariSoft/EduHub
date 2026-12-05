// Pricing mode is a UI convenience; the server validates and stores Price only.
(function () {
  'use strict';
  const form = document.getElementById('course-editor');
  if (!form) return;
  const price = form.querySelector('[name="Price"]');
  const free = form.querySelector('[name="editorPriceMode"][value="free"]');
  const paid = form.querySelector('[name="editorPriceMode"][value="paid"]');
  if (!price || !free || !paid || free.disabled || free.matches(':disabled')) return;
  let lastPaid = Number(price.value) > 0 ? price.value : '';
  free.addEventListener('change', function () {
    if (!free.checked) return;
    if (Number(price.value) > 0) lastPaid = price.value;
    price.value = '0';
  });
  paid.addEventListener('change', function () {
    if (!paid.checked) return;
    if (Number(price.value) === 0) price.value = lastPaid;
    price.focus();
  });
  price.addEventListener('input', function () {
    if (price.value === '') return;
    free.checked = Number(price.value) === 0;
    paid.checked = Number(price.value) > 0;
    if (paid.checked) lastPaid = price.value;
  });
})();

(function () {
  'use strict';
  const form = document.getElementById('course-editor');
  if (!form) return;
  const area = form.querySelector('[name="Description"]');
  const format = form.querySelector('input[type="checkbox"][name="DescriptionIsFormatted"]');
  const formattedPreview = document.getElementById('description-preview');
  if (area && format && formattedPreview) {
    function inline(parent, value) {
      if (!format.checked) { parent.append(document.createTextNode(value)); return; }
      const pattern = /\*\*([^*\r\n]+)\*\*|\*([^*\r\n]+)\*/g;
      let pos = 0;
      for (const m of value.matchAll(pattern)) {
        parent.append(document.createTextNode(value.slice(pos, m.index)));
        const el = document.createElement(m[1] !== undefined ? 'strong' : 'em');
        el.textContent = m[1] ?? m[2]; parent.append(el); pos = m.index + m[0].length;
      }
      parent.append(document.createTextNode(value.slice(pos)));
    }
    function render() {
      formattedPreview.replaceChildren(); let list = null;
      for (const line of area.value.replace(/\r\n?/g, '\n').split('\n')) {
        if (format.checked && line.startsWith('- ')) {
          if (!list) { list = document.createElement('ul'); formattedPreview.append(list); }
          const li = document.createElement('li'); inline(li, line.slice(2)); list.append(li);
        } else {
          list = null;
          const p = document.createElement(line ? 'p' : 'br'); if (line) inline(p, line); formattedPreview.append(p);
        }
      }
    }
    area.addEventListener('input', render); format.addEventListener('change', render); render();
  }
  if (area && format && !area.matches(':disabled')) {
    form.querySelectorAll('[data-format]').forEach(button => button.addEventListener('click', () => {
      const start = area.selectionStart, end = area.selectionEnd;
      const selected = area.value.slice(start, end);
      const mode = button.dataset.format;
      const text = mode === 'bold' ? '**' + (selected || 'text') + '**' : mode === 'italic' ? '*' + (selected || 'text') + '*' : (selected || 'Item').split('\n').map(s => '- ' + s).join('\n');
      if (area.value.length - (end - start) + text.length > 5000) return;
      area.setRangeText(text, start, end, 'select');
      format.checked = true;
      area.focus();
      area.dispatchEvent(new Event('input', { bubbles: true }));
    }));
  }
  const input = form.querySelector('input[type="file"][name="Thumbnail"]');
  if (!input || input.matches(':disabled')) return;
  const drop = document.getElementById('thumbnail-drop'), preview = document.getElementById('thumbnail-preview');
  const message = document.getElementById('thumbnail-message'), clear = document.getElementById('thumbnail-clear');
  const existing = document.getElementById('thumbnail-existing');
  const remove = form.querySelector('input[type="checkbox"][name="RemoveThumbnail"]');
  let url;
  function resetPreview() {
    if (url) URL.revokeObjectURL(url);
    url = undefined; preview.removeAttribute('src'); preview.hidden = true; clear.hidden = true;
    if (existing) existing.hidden = !!remove?.checked;
  }
  function refresh() {
    resetPreview();
    input.setCustomValidity(''); message.textContent = '';
    const file = input.files[0]; if (!file) return;
    if (!/\.(jpe?g|png)$/i.test(file.name) || file.size < 1 || file.size > 5 * 1024 * 1024) {
      input.setCustomValidity('Choose a JPG or PNG image up to 5 MB.'); message.textContent = input.validationMessage; clear.hidden = false; return;
    }
    if (remove) remove.checked = false;
    if (existing) existing.hidden = true;
    url = URL.createObjectURL(file); preview.src = url; preview.hidden = false; clear.hidden = false;
    message.textContent = file.name + ' — ready to upload when saved.';
  }
  input.addEventListener('change', refresh);
  clear.addEventListener('click', () => { input.value = ''; refresh(); });
  if (remove) remove.addEventListener('change', () => { if (remove.checked) input.value = ''; refresh(); });
  drop.addEventListener('dragover', e => { e.preventDefault(); drop.classList.add('is-dragover'); });
  drop.addEventListener('dragleave', () => drop.classList.remove('is-dragover'));
  drop.addEventListener('drop', e => {
    e.preventDefault(); drop.classList.remove('is-dragover');
    if (e.dataTransfer.files.length !== 1) { message.textContent = 'Drop one image at a time.'; return; }
    try { input.files = e.dataTransfer.files; refresh(); } catch (_) { message.textContent = 'Please use the file picker.'; }
  });
  form.addEventListener('submit', () => { if (input.files.length) message.textContent = 'Uploading and saving course…'; });
  window.addEventListener('pagehide', () => { if (url) URL.revokeObjectURL(url); });
})();
