// Setups tab (Chris, 12-24: "need a way to compare iracing setups"): two sessions he drove side by side, what differs
// first. The reading and comparing are Soma's (SetupsSource, SetupCompare); this only asks and draws.
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  // sessions: every one he drove, newest first; report: the pair drawn; reads: races.db's change count last seen;
  // stale: it changed while the tab was hidden; asking: the latest request, so an older answer arriving late is dropped.
  let sessions = [], loaded = false, report = null, reads = null, stale = false, asking = 0;

  async function getJson(url) {
    const r = await fetch(url, { signal: AbortSignal.timeout(30000) }); // a long race not read before takes a few seconds
    if (!r.ok) throw new Error(await r.text());
    return r.json();
  }

  const keyOf = s => `${s.recording}|${s.subsessionId}|${s.sessionNum}`;
  const hidden = () => document.querySelector('section[data-page="setups"]').hidden;
  const when = s => new Date(s.startedUtc).toLocaleString(undefined, { weekday: "short", month: "short", day: "numeric", hour: "2-digit", minute: "2-digit" });
  const kind = s => `${s.type}${s.testDrive ? " (test drive)" : ""}`;
  const item = s => ({
    value: keyOf(s), title: `${s.track} · ${kind(s)}`, detail: `${when(s)} · ${s.car} · ${s.laps} laps`,
    box: `${when(s)} · ${kind(s)} · ${s.track} · ${s.car}`,
  });
  const pick = (id, label) => somaPicker($(id), {
    label, placeholder: "Type a track, car, day or session type...", none: "No session matches", choose: () => void show(),
  });
  const a = pick("su-a", "First session"), b = pick("su-b", "Second session");

  // To start: the newest session, against the one before it from another event in the same car, at that track if there is one.
  function firstPair() {
    const now = sessions[0], others = sessions.filter(s => s.recording !== now.recording && s.car === now.car);
    return [others.find(s => s.trackId === now.trackId && s.type === now.type) ?? others.find(s => s.trackId === now.trackId) ?? others[0] ?? now, now];
  }

  async function loadSessions() {
    try { sessions = await getJson("/api/debrief/sessions"); } catch (e) { note(e.message); return; }
    loaded = true; stale = false;
    if (!sessions.length) { note("No sessions in races.db yet."); return; }
    const has = v => sessions.some(s => keyOf(s) === v), [first, second] = firstPair(), items = sessions.map(item);
    a.set(items, has(a.value) ? a.value : keyOf(first));
    b.set(items, has(b.value) ? b.value : keyOf(second));
    await show();
  }

  const note = text => { $("su-body").innerHTML = `<p class="note">${esc(text)}</p>`; };

  async function show() {
    const ask = ++asking;
    if (!report) note("Reading the recordings...");
    try {
      const d = await getJson(`/api/setups?a=${encodeURIComponent(a.value)}&b=${encodeURIComponent(b.value)}`);
      if (ask !== asking) return;
      report = d;
      draw();
    } catch (e) { if (ask === asking) { report = null; note(e.message); } }
  }

  const sideName = s => {
    if (!s) return "no setup recorded";
    const name = s.name.replace(/\.sto$/i, "") || "unnamed";
    return !s.fixed ? name : name === "fixed" ? "fixed setup" : `${name} (fixed setup)`;
  };
  const table = (rows, d) => `<table class="db-t su-t"><thead><tr><th></th><th class="su-from">${esc(sideName(d.a))}</th><th class="su-ch"><span class="vh">Change</span></th><th>${esc(sideName(d.b))}</th></tr></thead><tbody>${rows}</tbody></table>`;
  // Higher or lower than the first setup, never better or worse: the colours are warm and cool, not green and red.
  const change = c => c ? `<span class="su-${c.up ? "up" : "down"}" title="${esc(c.by ?? "")} ${c.up ? "higher" : "lower"}">${c.up ? "▲" : "▼"}${c.by ? ` ${esc(c.by)}` : ""}</span>` : "";
  const row = r => `<tr class="${r.same ? "" : "diff"}"><td>${esc([r.part, r.name].filter(Boolean).join(" · "))}</td><td class="su-from">${esc(r.a ?? "–")}</td><td class="su-ch">${change(r.change)}</td><td>${esc(r.b ?? "–")}</td></tr>`;

  function garage(d) {
    const all = $("su-all").checked, shown = d.garage.filter(r => all || !r.same), same = d.garage.filter(r => r.same).length;
    let section = null;
    const rows = shown.map(r => {
      const head = r.section !== section ? `<tr class="win"><td colspan="4">${esc(r.section)}</td></tr>` : "";
      section = r.section;
      return head + row(r);
    }).join("");
    const count = `${d.garage.length - same} differ, ${same} the same`;
    return `<section class="grp"><h3>Garage <span class="bf-hint">${count}</span></h3>${rows ? table(rows, d) : `<p class="note">Nothing differs.</p>`}</section>`;
  }

  function draw() {
    const d = report;
    if (!d) return;
    if (!d.a && !d.b) { note("Neither recording has a setup you drove."); return; }
    const small = (title, hint, rows) => rows.length ? `<section class="grp"><h3>${title} <span class="bf-hint">${hint}</span></h3>${table(rows.map(row).join(""), d)}</section>` : "";
    $("su-body").innerHTML = `<div class="db-board"><div class="db-col">${garage(d)}</div><div class="db-col">`
      + small("In the car", "as you last had them; the garage sheet has them as loaded", d.inCar)
      + small("Weather", "lowest to highest while you drove", d.weather) + `</div></div>`;
  }

  // races.db changed: the lists follow, now if the tab is open, else when it opens. His picks stay.
  function onStatus(st) {
    if (st.raceDbChanges === reads) return;
    reads = st.raceDbChanges;
    if (!loaded) return;
    if (hidden()) stale = true; else void loadSessions();
  }

  $("su-all").addEventListener("change", draw);
  document.addEventListener("soma:status", e => onStatus(e.detail));
  document.querySelector('.tabs button[data-page="setups"]').addEventListener("click", () => { if (!loaded || stale) void loadSessions(); });
  if (!hidden()) void loadSessions();
})();
