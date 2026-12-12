// Race briefing tab (Chris, 12-11): what races.db knows for a track and car, the race plan from his rules, and what
// to get in practice. The numbers are worked out by Soma (BriefingSource); this only asks and draws.
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  let combos = [], loaded = false, asked = 0, typing = 0;

  async function getJson(url) {
    const r = await fetch(url, { signal: AbortSignal.timeout(10000) });
    if (!r.ok) throw new Error(await r.text());
    return r.json();
  }

  // The tracks and cars in races.db; the one iRacing has loaded first, else the newest.
  async function loadCombos() {
    combos = await getJson("/api/briefing/options");
    const state = await getJson("/api/state").catch(() => null);
    const current = state?.status?.track?.id;
    const pick = combos.findIndex(c => c.trackId === current);
    $("bf-combo").innerHTML = combos.map((c, i) =>
      `<option value="${i}">${esc(c.track)} · ${esc(c.car)} (${c.sessions} ${c.sessions === 1 ? "session" : "sessions"})</option>`).join("");
    $("bf-combo").value = String(Math.max(0, pick));
    loaded = true;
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
    const c = combos[Number($("bf-combo").value)];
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
      $("bf-plan").innerHTML = rows([b.qualiFuel, ...b.plan].filter(Boolean));
      $("bf-rows").innerHTML = rows(b.rows);
      $("bf-todo").innerHTML = b.todo.length ? b.todo.map(t => `<li><b>${esc(t.what)}</b>: ${esc(t.value)}</li>`).join("") : "<li>Nothing: you're set.</li>";
    } catch (e) {
      if (ask === asked) note(`Briefing not read: ${e.message}`);
    }
  }

  function showLength(b) {
    const timed = b.laps == null && b.minutes != null, qTimed = b.qualiLaps == null && b.qualiMinutes != null;
    $("bf-timed").checked = timed;
    $("bf-qtimed").checked = qTimed;
    marks();
    $("bf-len").value = timed ? Math.round(b.minutes) : (b.laps ?? "");
    $("bf-qlen").value = qTimed ? Math.round(b.qualiMinutes) : (b.qualiLaps ?? "");
  }

  // The status carries its why: a styled tooltip on hover or keyboard focus, and hidden text for screen readers.
  const status = r => r.why
    ? `<span class="bf-st ${esc(r.status)}" tabindex="0" data-why="${esc(r.why)}">${esc(r.status)}<span class="vh">: ${esc(r.why)}</span></span>`
    : `<span class="bf-st ${esc(r.status)}">${esc(r.status)}</span>`;
  const rows = list => list.map(r => `<li>${status(r)}` +
    `<span><span class="what">${esc(r.what)}</span>: ${esc(r.value)}</span><span class="src">${esc(r.source)}</span></li>`).join("");

  function note(text) { $("bf-note").textContent = text; $("bf-note").hidden = !text; }

  async function open() {
    try {
      if (!loaded) await loadCombos();
      await draw(false);
    } catch (e) { note(`Briefing not read: ${e.message}`); }
  }

  $("bf-combo").addEventListener("change", () => draw(false));
  // The word on the chosen side of each switch is the bright one.
  function marks() {
    $("bf-laps-w").classList.toggle("on", !$("bf-timed").checked);
    $("bf-min-w").classList.toggle("on", $("bf-timed").checked);
    $("bf-qlaps-w").classList.toggle("on", !$("bf-qtimed").checked);
    $("bf-qmin-w").classList.toggle("on", $("bf-qtimed").checked);
    $("bf-dry-w").classList.toggle("on", !$("bf-wet").checked);
    $("bf-wet-w").classList.toggle("on", $("bf-wet").checked);
  }
  for (const id of ["bf-timed", "bf-qtimed", "bf-wet"]) $(id).addEventListener("change", () => { marks(); draw(true); });
  for (const id of ["bf-len", "bf-qlen"]) $(id).addEventListener("input", () => { clearTimeout(typing); typing = setTimeout(() => draw(true), 400); });
  document.querySelector('.tabs button[data-page="briefing"]').addEventListener("click", open);
  if (!document.querySelector('section[data-page="briefing"]').hidden) open();
})();
