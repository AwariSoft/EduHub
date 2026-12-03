/* Landing page only. Real course searches remain server-side; JS enhances the local design preview. */
(function () {
  "use strict";
  var root = document.querySelector(".eh-landing");
  if (!root) return;
  // Scale the two illustrative artboards as complete units (including original vector dimensions).
  var artboards = [[root.querySelector(".eh-showcase"), 764], [root.querySelector(".eh-project-figure"), 596]];
  function scaleArtboards() {
    artboards.forEach(function (entry) {
      if (entry[0]) entry[0].style.setProperty("--eh-artboard-scale", String(entry[0].clientWidth / entry[1]));
    });
  }
  scaleArtboards();
  if (typeof ResizeObserver !== "undefined") {
    var observer = new ResizeObserver(scaleArtboards);
    artboards.forEach(function (entry) { if (entry[0]) observer.observe(entry[0]); });
  } else window.addEventListener("resize", scaleArtboards, { passive: true });

  // Native details keep the FAQ usable without JS; enhance to one-open-at-a-time.
  var faq = Array.from(root.querySelectorAll(".eh-faq-item"));
  faq.forEach(function (item) {
    item.addEventListener("toggle", function () {
      if (item.open) faq.forEach(function (other) { if (other !== item) other.open = false; });
    });
  });
  function openFaqFromHash() {
    var hash = window.location.hash;
    if (!hash.startsWith("#faq-")) return;
    var item = document.getElementById(hash.slice(1));
    if (item && item.tagName === "DETAILS") item.open = true;
  }
  window.addEventListener("hashchange", openFaqFromHash);
  openFaqFromHash();
  if (root.dataset.designPreview !== "true") return;

  var cards = Array.from(root.querySelectorAll("[data-demo-course]"));
  var filters = Array.from(root.querySelectorAll("[data-demo-filter]"));
  var search = root.querySelector("[data-landing-search]");
  var input = root.querySelector("#eh-hero-query");
  var empty = root.querySelector("#eh-demo-no-results");
  var active = "Most popular";
  var query = "";
  function normalize(value) { return value.toLowerCase().replace(/[^a-z0-9]+/g, " ").trim(); }
  function update() {
    var terms = normalize(query).split(" ").filter(Boolean);
    var shown = 0;
    cards.forEach(function (card) {
      var category = card.dataset.category;
      var words = normalize(card.dataset.search || "");
      var matches = (active === "Most popular" || category === active) && terms.every(function (term) { return words.indexOf(term) !== -1; });
      card.hidden = !matches;
      if (matches) shown++;
    });
    if (empty) empty.hidden = shown !== 0;
    filters.forEach(function (button) {
      var selected = button.dataset.demoFilter === active;
      button.classList.toggle("is-active", selected);
      button.setAttribute("aria-pressed", String(selected));
    });
  }
  function resetTo(term) {
    active = "Most popular";
    query = term || "";
    if (input) input.value = query;
    update();
    var section = document.getElementById("courses");
    if (section) section.scrollIntoView({ block: "start" });
  }
  filters.forEach(function (button) { button.addEventListener("click", function () { active = button.dataset.demoFilter; query = ""; if (input) input.value = ""; update(); }); });
  if (search) search.addEventListener("submit", function (e) { e.preventDefault(); resetTo(input ? input.value : ""); });
  root.querySelectorAll("[data-demo-search]").forEach(function (link) { link.addEventListener("click", function (e) { e.preventDefault(); resetTo(link.dataset.demoSearch); }); });
  root.querySelectorAll("[data-demo-reset]").forEach(function (link) { link.addEventListener("click", function (e) { e.preventDefault(); resetTo(""); }); });
  var initialQuery = new URLSearchParams(window.location.search).get("q");
  if (initialQuery) { query = initialQuery; if (input) input.value = query; update(); }

  var storyGrid = root.querySelector("[data-story-grid]");
  var stories = Array.from(root.querySelectorAll("[data-story-card]"));
  var position = root.querySelector("[data-story-position]");
  var selected = 0;
  function moveStory(delta) {
    if (!storyGrid || !stories.length) return;
    selected = (selected + delta + stories.length) % stories.length;
    stories.forEach(function (story, index) { story.classList.toggle("is-highlighted", index === selected); });
    for (var i = 0; i < stories.length; i++) storyGrid.appendChild(stories[(selected + i) % stories.length]);
    if (position) position.textContent = String(selected + 1).padStart(2, "0") + " / " + String(stories.length).padStart(2, "0");
  }
  var previous = root.querySelector("[data-story-prev]");
  var next = root.querySelector("[data-story-next]");
  if (previous) previous.addEventListener("click", function () { moveStory(-1); });
  if (next) next.addEventListener("click", function () { moveStory(1); });
})();
