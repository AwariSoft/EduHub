(() => { "use strict";
  const shell = document.querySelector(".eh-original-workspace");
  const button = shell?.querySelector("[data-eh-sidebar-collapse]");
  if (!shell || !button) return;
  button.addEventListener("click", () => {
    const collapsed = shell.classList.toggle("eh-ws-collapsed");
    const label = collapsed ? "Expand sidebar" : "Collapse sidebar";
    button.setAttribute("aria-expanded", String(!collapsed));
    button.setAttribute("aria-label", label);
    button.title = label;
    button.querySelector(".eh-ws-label").textContent = label;
    const icon = button.querySelector("i");
    icon.classList.toggle("fa-angles-left", !collapsed);
    icon.classList.toggle("fa-angles-right", collapsed);
  });
})();
