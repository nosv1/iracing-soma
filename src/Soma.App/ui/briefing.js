// Race briefing tab (Chris, 12-11): what races.db knows for a track and car, the race plan from his rules, and what
// to get in practice. The numbers are worked out by Soma (BriefingSource); this only asks and draws.
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  // combos: the tracks and cars in races.db; pick: the one shown (an index into combos); shown: the indexes in the
  // open list; active: the keyboard's place in shown.
  // session: "trackId:carId" of the session iRacing has loaded ("" for none); follow: the pick tracks it (his ask,
  // 12-11: automatic on joining) until he picks another by hand; watching: a session check is under way.
  let combos = [], pick = -1, shown = [], active = -1, loaded = false, asked = 0, typing = 0;
  let session = "", follow = true, watching = false, reads = 0;
  // Live practice reads races.db on a timer (12-12, his: a countdown "so that I'm not wondering"): when it's due, by
  // this page's clock, synced at every session check; null when practice isn't being read.
  let nextReadAt = null;
  const keyOf = c => c ? `${c.trackId}:${c.carId}` : "";
  const liveIndex = () => session ? combos.findIndex(c => keyOf(c) === session) : -1;
  const label = c => `${c.track} · ${c.car} (${c.sessions} ${c.sessions === 1 ? "session" : "sessions"})`;

  async function getJson(url) {
    const r = await fetch(url, { signal: AbortSignal.timeout(10000) });
    if (!r.ok) throw new Error(await r.text());
    return r.json();
  }

  // The tracks and cars in races.db, and the loaded session's even when races.db has none of it yet. Following: the
  // session's, else the newest. Not following: the same one he picked.
  async function loadCombos() {
    const kept = follow ? "" : keyOf(combos[pick]);
    const state = await getJson("/api/state").catch(() => null); // no state: nothing to follow, the newest is shown
    session = keyOf(state?.status?.session);
    reads = state?.status?.raceDbChanges ?? reads; // what this load already shows
    combos = await getJson("/api/briefing/options");
    const want = follow ? liveIndex() : combos.findIndex(c => keyOf(c) === kept);
    pick = combos.length ? Math.max(0, want) : -1;
    $("bf-combo").value = pick >= 0 ? label(combos[pick]) : "";
    liveButton();
    loaded = true;
  }

  // "Current session" shows when a session is loaded and another track or car is shown.
  function liveButton() { $("bf-live").hidden = !session || keyOf(combos[pick]) === session; }

  // Every 5 s while the tab is open: a new session (joined, or another car) is picked and briefed on its own.
  async function watch() {
    if (watching || !loaded || document.querySelector('section[data-page="briefing"]').hidden) return;
    watching = true;
    try {
      const state = await getJson("/api/state");
      const now = keyOf(state?.status?.session), read = state?.status?.raceDbChanges ?? 0;
      const next = state?.status?.nextRead;
      nextReadAt = typeof next === "number" ? Date.now() + next * 1000 : null;
      showNextRead();
      if (document.activeElement === $("bf-combo")) return; // he's picking: try again on the next check
      if (now !== session) {
        follow = true;
        await loadCombos();
        await draw(false);
      } else if (read !== reads) {
        await loadCombos(); // the counts, and any track or car new to races.db; his pick kept
        await draw(true); // his typed lengths kept
      }
      reads = read;
    } catch (e) {
      note(`Session not read: ${e.message}`);
    } finally {
      watching = false;
    }
  }

  // The picker (his ask, 12-11: typeable): every typed word must be in the track or car; the shown pick lists all.
  function filter() {
    const text = $("bf-combo").value, words = text.toLowerCase().split(/\s+/).filter(Boolean);
    const all = pick >= 0 && text === label(combos[pick]);
    shown = combos.map((_, i) => i).filter(i => all || words.every(w => label(combos[i]).toLowerCase().includes(w)));
    active = shown.length ? Math.max(0, shown.indexOf(pick)) : -1;
    render();
  }

  function render() {
    const list = $("bf-list");
    list.innerHTML = shown.length
      ? shown.map((i, n) => `<li role="option" id="bf-opt-${n}" data-i="${i}" aria-selected="${n === active}"><b>${esc(combos[i].track)}</b>` +
        `<span>${esc(combos[i].car)} · ${combos[i].sessions} ${combos[i].sessions === 1 ? "session" : "sessions"}` +
        `${keyOf(combos[i]) === session ? " · loaded in iRacing" : ""}</span></li>`).join("")
      : `<li class="none">No track or car matches</li>`;
    list.hidden = false;
    $("bf-combo").setAttribute("aria-expanded", "true");
    $("bf-combo").setAttribute("aria-activedescendant", active >= 0 ? `bf-opt-${active}` : "");
    list.querySelector('[aria-selected="true"]')?.scrollIntoView({ block: "nearest" });
  }

  // Closing puts the shown pick back in the box, so it never sits empty or half typed.
  function close() {
    $("bf-list").hidden = true;
    $("bf-combo").setAttribute("aria-expanded", "false");
    $("bf-combo").removeAttribute("aria-activedescendant");
    if (pick >= 0) $("bf-combo").value = label(combos[pick]);
  }

  function choose(i) {
    if (!Number.isInteger(i) || i < 0 || i >= combos.length) { close(); return; }
    const changed = i !== pick;
    pick = i;
    follow = keyOf(combos[i]) === session;
    liveButton();
    close();
    if (changed) void draw(false); // draw shows its own failures in the note
  }

  function keys(e) {
    const open = !$("bf-list").hidden;
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      if (!open) { filter(); return; }
      if (shown.length) { active = Math.min(shown.length - 1, Math.max(0, active + (e.key === "ArrowDown" ? 1 : -1))); render(); }
    } else if (e.key === "Enter" && open) {
      e.preventDefault();
      choose(shown[active]);
    } else if (e.key === "Escape" && open) {
      e.preventDefault();
      close();
    }
  }

  // Race and qualifying lengths as typed: laps, or minutes when the switch says timed.
  function part(inputId, switchId, lapsKey, minutesKey) {
    const n = Number($(inputId).value);
    if (!Number.isFinite(n) || n <= 0) return "";
    return $(switchId).checked ? `&${minutesKey}=${n}` : `&${lapsKey}=${Math.round(n)}`;
  }
  const lengthQuery = () => part("bf-len", "bf-timed", "laps", "minutes") + part("bf-qlen", "bf-qtimed", "qlaps", "qminutes");

  // A newer request wins: an answer for an older pick is dropped.
  async function draw(useTyped) {
    const c = combos[pick];
    if (!c) { note("No tracks in races.db yet: record a session first."); return; }
    const ask = ++asked;
    try {
      const wet = $("bf-wet").checked ? "&wet=1" : "";
      const b = await getJson(`/api/briefing?track=${c.trackId}&car=${c.carId}${wet}${useTyped ? lengthQuery() : ""}`);
      if (ask !== asked) return;
      note("");
      $("bf-ready").textContent = b.ready;
      if (!useTyped) showLength(b);
      $("bf-cards").innerHTML = b.cards.map(k => `<div class="bf-card"><small>${esc(k.label)}</small><b>${esc(k.big)}</b><span>${esc(k.small)}</span></div>`).join("");
      const open = new Set([...document.querySelectorAll(".bf-ev[open]")].map(d => d.dataset.what));
      $("bf-plan").innerHTML = rows([b.qualiFuel, ...b.plan].filter(Boolean), open);
      for (const el of document.querySelectorAll('input[name="bf-sg"]')) el.checked = el.value === b.strategy;
      $("bf-confirm").checked = !!b.confirmed;
      $("bf-rows").innerHTML = rows(b.rows, open);
      $("bf-todo").innerHTML = b.todo.length ? b.todo.map(t => `<li><b>${esc(t.what)}</b>: ${esc(t.value)}</li>`).join("") : "<li>Nothing: you're set.</li>";
    } catch (e) {
      if (ask === asked) note(`Briefing not read: ${e.message}`);
    }
  }

  function showLength(b) {
    const timed = b.laps == null && b.minutes != null, qTimed = b.qualiLaps == null && b.qualiMinutes != null;
    $(timed ? "bf-timed" : "bf-rlaps").checked = true;
    $(qTimed ? "bf-qtimed" : "bf-qlaps").checked = true;
    $("bf-len").value = timed ? Math.round(b.minutes) : (b.laps ?? "");
    $("bf-qlen").value = qTimed ? Math.round(b.qualiMinutes) : (b.qualiLaps ?? "");
  }

  // The status carries its why: a styled tooltip on hover or keyboard focus, and hidden text for screen readers.
  const status = r => r.why
    ? `<span class="bf-st ${esc(r.status)}" tabindex="0" data-why="${esc(r.why)}">${esc(r.status)}<span class="vh">: ${esc(r.why)}</span></span>`
    : `<span class="bf-st ${esc(r.status)}">${esc(r.status)}</span>`;
  // Every row's data, folded (his ask, 12-11: the evidence behind each number).
  // A redraw keeps the Data lists he had open (by row).
  const evidence = (r, open) => r.evidence?.length
    ? `<details class="bf-ev" data-what="${esc(r.what)}"${open.has(r.what) ? " open" : ""}><summary>Data: ${r.evidence.length} ${r.evidence.length === 1 ? "line" : "lines"}</summary><ul>${r.evidence.map(e => `<li>${esc(e)}</li>`).join("")}</ul></details>`
    : "";
  const rows = (list, open) => list.map(r => `<li>${status(r)}` +
    `<span><span class="what">${esc(r.what)}</span>: ${esc(r.value)}</span><span class="src">${esc(r.source)}</span>${evidence(r, open)}</li>`).join("");

  // His strategy (12-13): picking another unconfirms it; ticking confirms it for this track and car, and then Soma sets
  // the pit fuel and tyres when it calls the stop.
  async function saveStrategy(confirmed) {
    const c = combos[pick];
    if (!c) return;
    const strategy = document.querySelector('input[name="bf-sg"]:checked')?.value ?? "fullTanks";
    try {
      const r = await fetch(`/api/strategy?track=${c.trackId}&car=${c.carId}`, { method: "POST", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ strategy, confirmed }), signal: AbortSignal.timeout(10000) });
      if (!r.ok) throw new Error(`HTTP ${r.status}`);
      await draw(true);
    } catch (e) {
      note(`Strategy not saved: ${e.message}`);
    }
  }

  function note(text) { $("bf-note").textContent = text; $("bf-note").hidden = !text; }

  async function open() {
    try {
      if (!loaded) await loadCombos();
      await draw(false);
    } catch (e) { note(`Briefing not read: ${e.message}`); }
  }

  $("bf-live").addEventListener("click", () => { follow = true; if (liveIndex() >= 0) choose(liveIndex()); });
  setInterval(() => void watch(), 5000); // watch shows its own failures in the note
  setInterval(showNextRead, 1000);

  function showNextRead() {
    const el = $("bf-next");
    el.hidden = nextReadAt === null;
    if (nextReadAt === null) return;
    const left = Math.ceil((nextReadAt - Date.now()) / 1000);
    el.textContent = left > 0 ? `Practice read in ${left} s` : "Reading practice…";
  }
  $("bf-combo").addEventListener("input", filter);
  $("bf-combo").addEventListener("focus", () => { $("bf-combo").select(); filter(); });
  $("bf-combo").addEventListener("blur", close);
  $("bf-combo").addEventListener("keydown", keys);
  // mousedown, not click: the box's blur would close the list before a click lands.
  $("bf-list").addEventListener("mousedown", e => {
    e.preventDefault();
    const li = e.target.closest("li[data-i]");
    if (li) choose(Number(li.dataset.i));
  });
  for (const id of ["bf-rlaps", "bf-timed", "bf-qlaps", "bf-qtimed", "bf-dry", "bf-wet"]) $(id).addEventListener("change", () => draw(true));
  for (const el of document.querySelectorAll('input[name="bf-sg"]')) el.addEventListener("change", () => { $("bf-confirm").checked = false; saveStrategy(false); });
  $("bf-confirm").addEventListener("change", () => saveStrategy($("bf-confirm").checked));
  for (const id of ["bf-len", "bf-qlen"]) $(id).addEventListener("input", () => { clearTimeout(typing); typing = setTimeout(() => draw(true), 400); });
  document.querySelector('.tabs button[data-page="briefing"]').addEventListener("click", open);
  if (!document.querySelector('section[data-page="briefing"]').hidden) open();
})();
