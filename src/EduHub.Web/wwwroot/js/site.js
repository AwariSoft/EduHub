// Progressive enhancement. Pages work without this file.
(function () {
  "use strict";

  // Disable submit buttons on forms that mark themselves data-eh-loading, to prevent double posts.
  document.querySelectorAll("form[data-eh-loading]").forEach(function (form) {
    form.addEventListener("submit", function (event) {
      if (!form.checkValidity()) {
        return;
      }
      var submit = form.querySelector("button[type='submit'], input[type='submit']");
      if (submit) {
        submit.disabled = true;
        submit.setAttribute("aria-busy", "true");
      }
    });
  });

  // Keep the workspace navigation toggler's aria-expanded in step with its offcanvas drawer.
  ["shown.bs.offcanvas", "hidden.bs.offcanvas"].forEach(function (type) {
    document.addEventListener(type, function (event) {
      if (event.target.id !== "workspaceNav") {
        return;
      }
      var expanded = type === "shown.bs.offcanvas" ? "true" : "false";
      document.querySelectorAll("[data-bs-target='#workspaceNav']").forEach(function (toggle) {
        toggle.setAttribute("aria-expanded", expanded);
      });
    });
  });
})();
