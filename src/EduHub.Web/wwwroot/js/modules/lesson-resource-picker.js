(() => {
  const input = document.getElementById('lesson-resource-file');
  const submit = document.getElementById('resource-submit');
  const status = document.getElementById('resource-selection');
  const form = document.getElementById('resource-upload');
  if (!input || !submit || !status || !form) return;
  function update() {
    const files = Array.from(input.files || []);
    const valid = files.length > 0 && files.length <= 4 && files.every(f => /\.(pdf|docx|pptx|zip)$/i.test(f.name) && f.size >= 5 && f.size <= 25 * 1024 * 1024);
    input.setCustomValidity(files.length && !valid ? 'Select 1–4 supported files, up to 25 MB each.' : '');
    submit.hidden = !files.length;
    submit.disabled = !valid;
    status.textContent = !files.length ? '' : valid ? files.map(f => f.name).join(', ') : 'Select 1–4 PDF, DOCX, PPTX or ZIP files up to 25 MB each.';
  }
  input.addEventListener('change', update);
  form.addEventListener('submit', event => {
    if (event.submitter?.classList.contains('eh-resource-remove')) {
      if (!window.confirm('Remove this resource from the lesson?')) event.preventDefault();
      return;
    }
    if (!input.reportValidity()) event.preventDefault();
  });
  update();
})();
