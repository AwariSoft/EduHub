(() => {
    const form = document.getElementById('quiz-form');
    if (!form) return;
    const questions = Array.from(form.querySelectorAll('[data-question]'));
    const buttons = Array.from(form.querySelectorAll('[data-go]'));
    function select(index) {
        questions.forEach((q, i) => { q.hidden = i !== index; });
        buttons.forEach((b, i) => b.setAttribute('aria-pressed', String(i === index)));
    }
    function update() {
        const answered = questions.filter(q => q.querySelector(':checked') || q.querySelector('input:not([type=radio])')?.value.trim()).length;
        document.getElementById('quiz-count').textContent = answered + ' answered · ' + (questions.length - answered) + ' unanswered';
    }
    buttons.forEach((b, i) => b.addEventListener('click', () => select(i)));
    form.querySelectorAll('[data-step]').forEach(b => b.addEventListener('click', () => {
        const index = Number(b.dataset.step);
        select(index);
        questions[index].querySelector('input').focus();
    }));
    form.addEventListener('input', update);
    form.addEventListener('invalid', e => {
        if (e.target === form.querySelector('input:invalid')) select(Number(e.target.closest('[data-question]').dataset.question));
    }, true);
    select(0);
    update();
})();
