// Receipt page: wires the print button. Print styles live in eduhub-commerce.css.
(function () {
    "use strict";

    document.querySelectorAll("[data-action='print']").forEach(function (button) {
        button.addEventListener("click", function () { window.print(); });
    });
})();
