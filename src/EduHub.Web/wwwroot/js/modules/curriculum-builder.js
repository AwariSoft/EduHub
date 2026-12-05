// Curriculum builder: native HTML5 drag-and-drop for sections and lessons.
// Progressive enhancement: the move buttons and forms in the page work without this script.
(function () {
  "use strict";

  var root = document.querySelector("[data-curriculum-root]");
  if (!root) return;

  var saveUrl = root.getAttribute("data-save-url");
  var tokenInput = root.querySelector('input[name="__RequestVerificationToken"]');
  var statusEl = document.getElementById("curriculum-status");
  var pendingSaves = 0, layoutFailed = false;
  var dragging = null; // { type, el, parent, next, before, dropped }

  function setStatus(message, isError) {
    if (!statusEl) return;
    statusEl.textContent = message;
    statusEl.className = "small mb-2 " + (isError ? "text-danger" : "text-success");
  }

  // Only the grip makes an item draggable, so text selection and form fields keep working.
  root.addEventListener("pointerdown", function (e) {
    var handle = e.target.closest("[data-drag-handle]");
    var item = handle && handle.closest("[data-drag-item]");
    if (item) item.setAttribute("draggable", "true");
  });

  function clearDraggable() {
    root.querySelectorAll('[draggable="true"]').forEach(function (el) {
      el.removeAttribute("draggable");
    });
  }
  root.addEventListener("pointerup", clearDraggable);
  root.addEventListener("pointercancel", clearDraggable);

  // Current order as the server expects it: sections with their lesson ids, top to bottom.
  function layout() {
    return Array.prototype.map.call(root.querySelectorAll("#sections > [data-drag-item='section']"), function (section) {
      return {
        sectionId: Number(section.getAttribute("data-section-id")),
        lessonIds: Array.prototype.map.call(
          section.querySelectorAll(":scope > .eh-lesson-list > [data-drag-item='lesson']"),
          function (lesson) { return Number(lesson.getAttribute("data-lesson-id")); })
      };
    });
  }

  function layoutKey() {
    return JSON.stringify(layout());
  }

  root.addEventListener("dragstart", function (e) {
    var item = e.target.closest ? e.target.closest("[data-drag-item]") : null;
    if (!item) return;
    dragging = {
      type: item.getAttribute("data-drag-item"),
      el: item,
      parent: item.parentNode,
      next: item.nextSibling,
      before: layoutKey(),
      dropped: false
    };
    e.dataTransfer.effectAllowed = "move";
    e.dataTransfer.setData("text/plain", "");
    item.classList.add("is-dragging");
  });

  root.addEventListener("dragover", function (e) {
    if (!dragging) return;
    var zone = dragging.type === "section"
      ? document.getElementById("sections")
      : (e.target.closest ? e.target.closest(".eh-lesson-list") : null);
    if (!zone || !root.contains(zone)) return;

    e.preventDefault();
    e.dataTransfer.dropEffect = "move";

    var target = e.target.closest ? e.target.closest("[data-drag-item='" + dragging.type + "']") : null;
    if (target && target !== dragging.el) {
      var rect = target.getBoundingClientRect();
      var after = e.clientY > rect.top + rect.height / 2;
      target.parentNode.insertBefore(dragging.el, after ? target.nextSibling : target);
    } else if (!target && dragging.type === "lesson") {
      zone.appendChild(dragging.el);
    }
  });

  root.addEventListener("drop", function (e) {
    if (!dragging) return;
    e.preventDefault();
    dragging.dropped = true;
    if (layoutKey() !== dragging.before) save();
  });

  root.addEventListener("dragend", function () {
    if (!dragging) return;
    dragging.el.classList.remove("is-dragging");
    dragging.el.removeAttribute("draggable");
    if (!dragging.dropped) {
      // Cancelled drag: put the item back where it started.
      var canRestore = dragging.next && dragging.next.parentNode === dragging.parent;
      dragging.parent.insertBefore(dragging.el, canRestore ? dragging.next : null);
    }
    dragging = null;
  });

  function save() {
    pendingSaves++;
    setStatus("Saving order…", false);
    fetch(saveUrl, {
      method: "POST",
      credentials: "same-origin",
      headers: {
        "Content-Type": "application/json",
        "RequestVerificationToken": tokenInput ? tokenInput.value : ""
      },
      body: JSON.stringify({ sections: layout() })
    })
      .then(function (res) {
        if (res.status === 204) {
          setStatus("Order saved.", false);
          return;
        }
        return res.json().catch(function () { return {}; }).then(function (data) {
          throw new Error(data.message || "The order could not be saved. Reload the page and try again.");
        });
      })
      .catch(function (err) {
        layoutFailed = true;
        setStatus(err.message + " Reload the page to see the saved order.", true);
      })
      .finally(function () { pendingSaves--; });
  }

  // Confirmation for destructive forms. Deliberately not used together with data-eh-loading.
  document.addEventListener("submit", function (e) {
    if (e.target.closest(".eh-course-workflow-actions") && (pendingSaves > 0 || window.ehBulkMediaBusy || layoutFailed)) {
      e.preventDefault();
      window.alert(layoutFailed ? "Reload the curriculum and confirm the saved order before submitting for review." : "Wait until the current curriculum save or video import finishes before changing course status.");
      return;
    }
    var message = e.target.getAttribute && e.target.getAttribute("data-confirm");
    if (message && !window.confirm(message)) e.preventDefault();
  });
})();

// Collapsing a section does not remove its lessons from the layout sent to the server.
document.querySelectorAll('.eh-section-toggle').forEach(function(button){
  button.addEventListener('click',function(){
    var list=document.getElementById(button.getAttribute('aria-controls'));
    if(!list)return;
    list.hidden=!list.hidden;
    button.setAttribute('aria-expanded',String(!list.hidden));
    var icon=button.querySelector('i');
    if(icon){icon.classList.toggle('fa-chevron-up',!list.hidden);icon.classList.toggle('fa-chevron-down',list.hidden);}
  });
});
