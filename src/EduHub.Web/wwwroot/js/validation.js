// Progressive enhancement only; server-side validation is authoritative.
// Writes the browser's message into each field's existing server-rendered message span (data-valmsg-for).
document.querySelectorAll('form[novalidate]').forEach(f => f.addEventListener('submit', e => {
  f.querySelectorAll('[data-valmsg-for]').forEach(s => { s.textContent = ''; });
  if (!f.checkValidity()) {
    e.preventDefault();
    f.classList.add('was-validated');
    f.querySelectorAll(':invalid').forEach(i => {
      const span = f.querySelector(`[data-valmsg-for="${i.name}"]`);
      if (span) span.textContent = i.validationMessage;
    });
  }
}));
