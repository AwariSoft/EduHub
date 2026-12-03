(() => {
    "use strict";
    const root = document.querySelector(".eh-auth");
    if (!root) return;
    root.querySelectorAll("[data-auth-toggle]").forEach(button => {
        const input = document.getElementById(button.dataset.authToggle);
        if (!(input instanceof HTMLInputElement) || input.type !== "password") return;
        const label = button.getAttribute("aria-label") || "Show password";
        button.hidden = false;
        button.addEventListener("click", () => {
            const show = input.type === "password";
            input.type = show ? "text" : "password";
            button.setAttribute("aria-pressed", String(show));
            button.setAttribute("aria-label", show ? label.replace(/^Show /, "Hide ") : label);
            button.querySelector("[data-auth-eye-open]").hidden = show;
            button.querySelector("[data-auth-eye-closed]").hidden = !show;
        });
    });
    const checks = value => ({length:value.length >= 8,digit:/[0-9]/.test(value),upper:/[A-Z]/.test(value),special:/[^A-Za-z0-9]/.test(value)});
    root.querySelectorAll("[data-auth-strength-for]").forEach(meter => {
        const input = document.getElementById(meter.dataset.authStrengthFor);
        if (!(input instanceof HTMLInputElement)) return;
        const update = () => {
            const c = checks(input.value);
            // A coarse local composition/length hint, not a security guarantee or server validator.
            let level = input.value.length === 0 ? 0 : 1;
            if (c.length && c.digit) level = 2;
            if (level === 2 && input.value.length >= 12) level = 3;
            if (level === 3 && c.upper && /[a-z]/.test(input.value) && c.special) level = 4;
            meter.dataset.level = String(level);
            meter.querySelector("[data-auth-strength-label]").textContent = ["Not entered","Weak","Basic","Better","Strong (estimate)"][level];
            root.querySelectorAll("[data-auth-rule]").forEach(rule => {
                const met = Boolean(c[rule.dataset.authRule]);
                rule.classList.toggle("is-met", met);
                rule.querySelector("[data-auth-rule-state]").textContent = met ? "met" : "not met";
            });
        };
        input.addEventListener("input", update);
        update();
    });
    root.querySelectorAll("[data-auth-match]").forEach(confirm => {
        const password = document.getElementById(confirm.dataset.authMatch);
        const note = root.querySelector(`[data-auth-match-note="${confirm.id}"]`);
        if (!(password instanceof HTMLInputElement) || !note) return;
        const icon = confirm.closest(".eh-auth-input")?.querySelector("[data-auth-match-valid]");
        const update = () => {
            const entered = confirm.value.length > 0;
            const matches = entered && confirm.value === password.value;
            note.hidden = !entered;
            if (icon) icon.hidden = !matches;
            note.classList.toggle("is-match", matches);
            note.textContent = entered ? (matches ? "Passwords match" : "Passwords do not match") : "";
            // Existing server-side Compare validation remains authoritative.
        };
        confirm.addEventListener("input", update);
        password.addEventListener("input", update);
        update();
    });
    root.querySelectorAll("input[type=email]").forEach(email => {
        const icon = email.closest(".eh-auth-input")?.querySelector("[data-auth-email-valid]");
        if (!icon) return;
        const update = () => { icon.hidden = !email.value || !email.validity.valid || email.classList.contains("input-validation-error"); };
        email.addEventListener("input", update);
        update();
    });
})();
