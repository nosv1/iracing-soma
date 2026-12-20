// One dropdown for every picker on the page (12-19, his: "need consistent drop downs everywhere now"). Type to filter
// (every typed word must be in the item); the arrow always opens the whole list; the first click in the box selects its
// text so typing replaces it, a second places the cursor; the list opens on typing, the arrow or Down, not on focus.
// Closing puts the chosen item back in the box, so it never sits empty or half typed. Each page gives the items
// ({ value, title, detail, box }: box is the text in the box, title by default) and what choosing one does.
(() => {
  "use strict";
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const MAX_ITEMS = 1000; // rule 3: a list longer than this is cut, not drawn
  let made = 0; // pickers made so far, for unique option ids

  window.somaPicker = (host, opts) => {
    if (!host || typeof opts?.choose !== "function") throw new Error("somaPicker needs a host element and a choose function");
    const id = host.id || `pick${++made}`;
    host.classList.add("pick");
    host.innerHTML = `<input type="text" role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="${id}-list" autocomplete="off"`
      + ` aria-label="${esc(opts.label)}" placeholder="${esc(opts.placeholder)}"><button type="button" class="pick-open" tabindex="-1"`
      + ` aria-label="Show all" title="Show all"><span aria-hidden="true">▾</span></button><ul id="${id}-list" role="listbox" aria-label="${esc(opts.label)}" hidden></ul>`;
    const box = host.querySelector("input"), arrow = host.querySelector("button"), list = host.querySelector("ul");
    // items: what can be picked; value: the chosen one's; shown: indexes into items in the open list; active: the
    // keyboard's place in shown; firstClick: the box just got focus, so the click's mouseup keeps the text selected.
    let items = [], value = null, shown = [], active = -1, firstClick = false;
    const text = it => it.box ?? it.title;
    const current = () => items.find(it => it.value === value);
    const isOpen = () => !list.hidden;

    function render() {
      list.innerHTML = shown.length
        ? shown.map((i, k) => `<li role="option" id="${id}-opt-${k}" data-k="${k}" aria-selected="${k === active}"><b>${esc(items[i].title)}</b>`
          + (items[i].detail ? `<span>${esc(items[i].detail)}</span>` : "") + "</li>").join("")
        : `<li class="none">${esc(opts.none ?? "Nothing matches")}</li>`;
      list.hidden = false;
      host.classList.add("open");
      box.setAttribute("aria-expanded", "true");
      box.setAttribute("aria-activedescendant", active >= 0 ? `${id}-opt-${active}` : "");
      list.querySelector('[aria-selected="true"]')?.scrollIntoView({ block: "nearest" });
    }
    function show(indexes) {
      shown = indexes;
      active = shown.length ? Math.max(0, shown.findIndex(i => items[i].value === value)) : -1;
      render();
    }
    const showAll = () => show(items.map((_, i) => i));
    function filter() {
      const typed = box.value, words = typed.toLowerCase().split(/\s+/).filter(Boolean);
      if (current() && typed === text(current())) { showAll(); return; }
      show(items.map((_, i) => i).filter(i => words.every(w => `${items[i].title} ${items[i].detail ?? ""} ${text(items[i])}`.toLowerCase().includes(w))));
    }
    function close() {
      list.hidden = true;
      host.classList.remove("open");
      box.setAttribute("aria-expanded", "false");
      box.removeAttribute("aria-activedescendant");
      box.value = current() ? text(current()) : "";
    }
    function choose(it) {
      if (!it) { close(); return; }
      const changed = it.value !== value;
      value = it.value;
      close();
      if (changed) opts.choose(it.value);
    }
    function keys(e) {
      if (e.key === "ArrowDown" || e.key === "ArrowUp") {
        e.preventDefault();
        if (!isOpen()) { filter(); return; }
        if (shown.length) { active = Math.min(shown.length - 1, Math.max(0, active + (e.key === "ArrowDown" ? 1 : -1))); render(); }
      } else if (e.key === "Enter" && isOpen()) {
        e.preventDefault();
        choose(items[shown[active]]);
      } else if (e.key === "Escape" && isOpen()) {
        e.preventDefault();
        close();
      }
    }

    box.addEventListener("input", filter);
    box.addEventListener("keydown", keys);
    box.addEventListener("blur", close);
    box.addEventListener("focus", () => { firstClick = true; box.select(); });
    box.addEventListener("mouseup", e => { if (firstClick) { e.preventDefault(); box.select(); } firstClick = false; });
    // mousedown with preventDefault: the box keeps focus, so its blur doesn't close what the arrow or a click opens.
    arrow.addEventListener("mousedown", e => {
      e.preventDefault();
      if (isOpen()) { close(); return; }
      if (document.activeElement !== box) { box.focus(); firstClick = false; }
      showAll();
    });
    list.addEventListener("mousedown", e => {
      e.preventDefault();
      const li = e.target.closest("li[data-k]");
      if (li) choose(items[shown[Number(li.dataset.k)]]);
    });

    return {
      /** New items, and the chosen value (left as it is when not given). An open list is filtered again. */
      set(next, chosen) {
        items = (next || []).slice(0, MAX_ITEMS);
        if (chosen !== undefined) value = chosen;
        if (isOpen()) filter(); else if (document.activeElement !== box) box.value = current() ? text(current()) : "";
      },
      get value() { return value; },
      /** He's in the box: a redraw shouldn't move the list under him. */
      get busy() { return document.activeElement === box; },
      box,
    };
  };
})();
