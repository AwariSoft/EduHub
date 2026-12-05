document.addEventListener('DOMContentLoaded', () => {
    const root = document.querySelector('[data-student-directory]'); if (!root) return;
    const content = root.querySelector('[data-directory-content]'), message = root.querySelector('[data-directory-message]');
    let request;
    async function navigate(target, push = true, focusDetail = false) {
        const url = new URL(target, location.href); if (url.origin !== location.origin) return;
        url.searchParams.delete('fragment');
        request?.abort(); const controller = new AbortController(); request = controller;
        const endpoint = new URL(url); endpoint.searchParams.set('fragment', 'true');
        content.setAttribute('aria-busy','true'); message.textContent = 'Loading students…';
        try {
            const response = await fetch(endpoint, {credentials:'same-origin',signal:controller.signal,headers:{'X-Requested-With':'XMLHttpRequest'}});
            if (!response.ok || response.redirected) throw new Error('Request failed');
            const html = await response.text(); if (controller.signal.aborted) return;
            content.innerHTML = html; if (push && url.href !== location.href) history.pushState(null,'',url);
            message.textContent = '';
            if (focusDetail) content.querySelector('[data-student-detail]')?.focus({preventScroll:false});
        } catch (error) { if (error.name !== 'AbortError') message.textContent = 'Could not load students. Please retry.'; }
        finally { if (request === controller) content.removeAttribute('aria-busy'); }
    }
    root.addEventListener('submit', e => { const form = e.target.closest('[data-directory-filter]'); if (!form) return; e.preventDefault(); const url = new URL(form.action,location.href); url.search = new URLSearchParams(new FormData(form)); navigate(url); });
    root.addEventListener('click', e => { const link = e.target.closest('a[data-directory-link]'); if (!link || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return; e.preventDefault(); navigate(link.href,true,link.hasAttribute('data-select-student')); });
    window.addEventListener('popstate', () => navigate(location.href,false));
});
