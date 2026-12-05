(() => {
    'use strict';
    for (const list of document.querySelectorAll('[data-eh-filter-list]')) {
        const buttons = [...list.querySelectorAll('[data-eh-filter]')];
        const items = [...list.querySelectorAll('[data-eh-item]')];
        const empty = list.querySelector('[data-eh-no-results]');
        for (const button of buttons) button.addEventListener('click', () => {
            const active = button.dataset.ehFilter;
            for (const item of items) item.hidden = active !== 'all' && item.dataset.ehItem !== active;
            for (const candidate of buttons) {
                candidate.classList.toggle('active', candidate === button);
                candidate.setAttribute('aria-pressed', String(candidate === button));
            }
            if (empty) empty.hidden = items.some(item => !item.hidden);
        });
    }
    const grid = document.querySelector('#certificate-grid');
    const search = document.querySelector('#certificate-search');
    const sort = document.querySelector('#certificate-sort');
    if (grid && search && sort) {
        const cards = [...grid.querySelectorAll('[data-eh-certificate]')];
        const empty = document.querySelector('[data-eh-certificate-empty]');
        const apply = () => {
            const query = search.value.trim().toLocaleLowerCase();
            const ordered = [...cards];
            if (sort.value !== 'default') ordered.sort((a,b) => (sort.value === 'desc' ? -1 : 1) * a.dataset.title.localeCompare(b.dataset.title));
            for (const card of ordered) {
                card.hidden = !card.dataset.title.toLocaleLowerCase().includes(query);
                grid.append(card);
            }
            if (empty) empty.hidden = cards.length === 0 || cards.some(card => !card.hidden);
        };
        search.addEventListener('input', apply);
        sort.addEventListener('change', apply);
    }
    const picture = document.querySelector('#Picture');
    const preview = document.querySelector('#student-avatar-preview');
    if (picture && preview) {
        const original = [...preview.childNodes].map(node => node.cloneNode(true));
        let url;
        picture.addEventListener('change', () => {
            if (url) URL.revokeObjectURL(url);
            url = undefined;
            const file = picture.files?.[0];
            preview.replaceChildren(...original.map(node => node.cloneNode(true)));
            if (!file || file.size > 2 * 1024 * 1024 || !['image/jpeg', 'image/png'].includes(file.type)) return;
            url = URL.createObjectURL(file);
            const image = document.createElement('img');
            image.src = url;
            image.alt = 'Selected profile picture preview';
            preview.replaceChildren(image);
            const remove = document.querySelector('#RemovePicture');
            if (remove) remove.checked = false;
        });
        window.addEventListener('pagehide', () => { if (url) URL.revokeObjectURL(url); });
    }
})();
