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
  // qrun: the qualifying laps he'll run (his up/down, 12-14), null = all possible; qpos: the laps possible last shown.
  let qrun = null, qpos = 0;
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

  // At every page poll while the tab is open (the page's soma:status, 12-19; every 5 s before): a new session (joined, or
  // another car) is picked and briefed on its own, and anything new in races.db (a practice read, the header's Refresh, a
  // finished recording) is drawn where he is.
  async function watch(status) {
    if (watching || !loaded || document.querySelector('section[data-page="briefing"]').hidden) return;
    watching = true;
    try {
      const now = keyOf(status?.session), read = status?.raceDbChanges ?? 0;
      const next = status?.nextRead;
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
    $("bf-combo").parentElement.classList.add("open");
    $("bf-combo").setAttribute("aria-expanded", "true");
    $("bf-combo").setAttribute("aria-activedescendant", active >= 0 ? `bf-opt-${active}` : "");
    list.querySelector('[aria-selected="true"]')?.scrollIntoView({ block: "nearest" });
  }

  // Closing puts the shown pick back in the box, so it never sits empty or half typed.
  function close() {
    $("bf-list").hidden = true;
    $("bf-combo").parentElement.classList.remove("open");
    $("bf-combo").setAttribute("aria-expanded", "false");
    $("bf-combo").removeAttribute("aria-activedescendant");
    if (pick >= 0) $("bf-combo").value = label(combos[pick]);
  }

  // The arrow: every track and car, the shown one marked; pressed again, closed.
  function showAll() {
    shown = combos.map((_, i) => i);
    active = shown.length ? Math.max(0, shown.indexOf(pick)) : -1;
    render();
  }

  function choose(i) {
    if (!Number.isInteger(i) || i < 0 || i >= combos.length) { close(); return; }
    const changed = i !== pick;
    pick = i;
    follow = keyOf(combos[i]) === session;
    liveButton();
    close();
    if (changed) void draw(applyPlan(planFor(combos[i]))); // a saved plan's inputs, else this track's; draw shows its own failures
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
  // Qualifying's last-lap rule and his laps, sent with every ask (12-14).
  const qualiQuery = () => `&qfinish=${$("bf-qflag").checked ? 0 : 1}${qrun ? `&qrun=${qrun}` : ""}${clockS($("bf-qend").value) ? `&qend=${clockS($("bf-qend").value)}` : ""}`;
  // The fastest class's lap as he types it (12-14, multiclass): m:ss.s or seconds; 0 when blank or not a lap.
  function lapS(text) {
    const m = /^\s*(?:(\d{1,2}):)?(\d{1,3}(?:\.\d+)?)\s*$/.exec(text || "");
    return m ? (Number(m[1] || 0) * 60) + Number(m[2]) : 0;
  }
  const tankL = () => { const v = Number($("bf-tank").value); return Number.isFinite(v) && v >= 1 ? v : 0; };
  const raceQuery = () => (lapS($("bf-lead").value) ? `&lead=${lapS($("bf-lead").value)}` : "") + (tankL() ? `&tank=${tankL()}` : "");
  // The window's end as he types it: m:ss, or whole minutes; 0 when blank or not a time.
  function clockS(text) {
    const m = /^\s*(\d{1,3})(?::([0-5]\d))?\s*$/.exec(text || "");
    return m ? (Number(m[1]) * 60) + Number(m[2] || 0) : 0;
  }
  // Save race plan (12-14, his): the inputs, the strategy confirmed and the qualifying leave-by time for this track
  // and car, in one go. plans: the saved ones (Soma's settings); dirty: inputs changed since this one was saved.
  let plans = [], dirty = false;
  const planFor = c => c ? plans.find(p => p.trackId === c.trackId && p.carId === c.carId) : undefined;
  async function loadPlans() {
    const r = await fetch("/api/state", { cache: "no-store", signal: AbortSignal.timeout(10000) });
    if (!r.ok) throw new Error(`HTTP ${r.status}`);
    plans = (await r.json()).settings?.racePlans ?? [];
  }
  function showSaved() {
    const p = planFor(combos[pick]);
    $("bf-saved").textContent = !p ? "Not saved" : dirty ? "Changed since saved" : `Saved ${new Date(p.savedUtc).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })}`;
    $("bf-saved").classList.toggle("warn", !p || dirty);
  }
  const clockText = s => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, "0")}`;
  // A saved plan's inputs back in the boxes; none: the boxes this track's own (lengths come from the session or races.db).
  function applyPlan(p) {
    const timed = p?.laps == null && p?.minutes != null, qTimed = p?.qualiLaps == null && p?.qualiMinutes != null;
    $("bf-timed").checked = timed; $("bf-rlaps").checked = !timed;
    $("bf-qtimed").checked = qTimed; $("bf-qlaps").checked = !qTimed;
    $("bf-len").value = p ? (p.laps ?? p.minutes ?? "") : "";
    $("bf-qlen").value = p ? (p.qualiLaps ?? p.qualiMinutes ?? "") : "";
    $("bf-qfin").checked = p?.qualiLastLapFinishes ?? true; $("bf-qflag").checked = !$("bf-qfin").checked;
    $("bf-qend").value = p?.qualiWindowEndS ? clockText(p.qualiWindowEndS) : "";
    $("bf-lead").value = p?.overallLeaderLapS ? lapText(p.overallLeaderLapS) : "";
    $("bf-tank").value = p?.tankL ?? "";
    $("bf-wet").checked = !!p?.wet; $("bf-dry").checked = !p?.wet;
    qrun = p?.qualiRun ?? null;
    dirty = false;
    return !!p;
  }
  async function savePlan() {
    const c = combos[pick];
    if (!c) return;
    const wet = $("bf-wet").checked ? "&wet=1" : "";
    try {
      const r = await fetch(`/api/raceplan?track=${c.trackId}&car=${c.carId}${wet}${lengthQuery()}${qualiQuery()}${raceQuery()}`, {
        method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ strategy: chosen.strategy, confirmed: true }),
        signal: AbortSignal.timeout(10000) });
      if (!r.ok) throw new Error(`HTTP ${r.status}`);
      await loadPlans();
      dirty = false;
      await draw(true);
    } catch (e) {
      note(`Race plan not saved: ${e.message}`);
    }
  }
  function showRun(b) {
    qpos = b.qualiPossible ?? 0;
    $("bf-runbox").hidden = !qpos;
    $("bf-qpos").textContent = String(qpos);
    $("bf-qrun").textContent = String(b.qualiRun ?? qpos);
    $("bf-qdn").disabled = (b.qualiRun ?? qpos) <= 1;
    $("bf-qup").disabled = (b.qualiRun ?? qpos) >= qpos;
  }
  function stepRun(by) {
    const now = qrun ?? qpos;
    qrun = Math.max(1, Math.min(qpos, now + by));
    void draw(true); // draw shows its own failures in the note
  }
  const lengthQuery = () => part("bf-len", "bf-timed", "laps", "minutes") + part("bf-qlen", "bf-qtimed", "qlaps", "qminutes");

  // A newer request wins: an answer for an older pick is dropped.
  async function draw(useTyped) {
    const c = combos[pick];
    if (!c) { note("No tracks in races.db yet: record a session first."); return; }
    const ask = ++asked;
    try {
      const wet = $("bf-wet").checked ? "&wet=1" : "";
      const b = await getJson(`/api/briefing?track=${c.trackId}&car=${c.carId}${wet}${useTyped ? lengthQuery() : ""}${qualiQuery()}${raceQuery()}`);
      if (ask !== asked) return;
      note("");
      $("bf-ready").textContent = b.ready;
      if (!useTyped) showLength(b);
      showRun(b);
      $("bf-tank").placeholder = b.tankL ? String(+b.tankL.toFixed(1)) : "";
      // The cards are information, not answers (12-14, his): one quiet line.
      $("bf-cards").innerHTML = b.cards.map(k => `<span>${esc(k.label)} <b>${esc(k.big)}</b> ${esc(k.small)}</span>`).join("");
      const open = new Set([...document.querySelectorAll(".bf-ev[open]")].map(d => d.dataset.what));
      $("bf-qout").innerHTML = rows([b.qualiFuel, b.qualiExit].filter(Boolean), open);
      showSaved();
      $("bf-plan").innerHTML = rows(b.plan, open);
      for (const el of document.querySelectorAll('input[name="bf-sg"]')) el.checked = el.value === b.strategy;
      $("bf-confirm").checked = !!b.confirmed;
      strategies(b);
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

  // The strategy charts (12-13, his, from the mock): stint bars and a race trace, the numbers Soma's (Briefing.Compare).
  const NAMES = { fullTanks: "Full tanks", aggressive: "Even stints", aggressiveTwo: "Full, then even", oneStopFewer: "Save a stop" };
  const COLOURS = { fullTanks: "var(--s1)", aggressive: "var(--s2)", aggressiveTwo: "var(--s4)", oneStopFewer: "var(--s3)" };
  const lapText = s => `${Math.floor(s / 60)}:${(s % 60).toFixed(2).padStart(5, "0")}`;
  // chosen: the strategy saved for this track and car, and whether it's confirmed; the rows' Race this buttons read it.
  let trace = null, hover = -1, chosen = { strategy: "fullTanks", confirmed: false };
  // Each strategy row picks (12-14, his: the picker beside the charts, doubling as confirmed): Race this = pick and
  // confirm; the confirmed one's button takes the confirmation back; picked but not confirmed asks to confirm.
  function raceButton(s) {
    const mine = s === chosen.strategy, on = mine && chosen.confirmed;
    const text = on ? "Racing this ✓" : mine ? "Confirm" : "Race this";
    return `<button type="button" class="sg-race${on ? " on" : mine ? " warn" : ""}" data-race="${s}" aria-pressed="${on}">${text}</button>`;
  }
  function strategies(b) {
    const lines = b.strategies ?? [];
    chosen = { strategy: b.strategy || "fullTanks", confirmed: !!b.confirmed };
    const appearing = $("bf-sg").hidden && lines.length > 0 && !!b.typicalLapS;
    $("bf-sg").hidden = !lines.length || !b.typicalLapS;
    if (appearing) chartsEnter();
    $("bf-pick").hidden = !$("bf-sg").hidden;
    $("bf-sg-none").hidden = !$("bf-sg").hidden;
    // With the length and his lap known, no lines means no stop (12-14, his: a 20 minute race said "needs the length").
    $("bf-sg-none").textContent = (b.laps || b.minutes) && b.typicalLapS
      ? "No stop needed: the race fits in one tank." : "Needs the race's length and your lap here.";
    if ($("bf-sg").hidden) { trace = null; return; }
    const laps = lines[0].stintLaps.reduce((a, n) => a + n, 0), best = Math.min(...lines.map(l => l.totalS));
    $("bf-stints").innerHTML = lines.map(l => {
      let lap = 0;
      const segs = l.stintLaps.map((n, i) => { const from = lap + 1; lap += n;
        return `<div class="sg-seg" style="flex:${n};background:${COLOURS[l.strategy]}" title="${esc(`${l.fuelL[i].toFixed(1)} L over ${n} laps`)}"><b>L${from}–${lap}</b>${l.fuelL[i].toFixed(1)} L</div>`; }).join("");
      let at = 0;
      const marks = l.stops.map((s, i) => { at += l.stintLaps[i];
        return `<span style="left:${(at / laps) * 100}%">${s.tyres ? "4 tyres" : "fuel"} · ${s.seconds.toFixed(0)} s</span>`; }).join("");
      const d = l.totalS - best;
      return `<div class="sg-row${l.strategy === chosen.strategy ? " chosen" : ""}"><h3><i class="sg-sw" style="background:${COLOURS[l.strategy]}"></i>${esc(NAMES[l.strategy])} <em>${d < 0.5 ? "best" : `+${d.toFixed(0)} s`} · at ${lapText(l.lapS)}</em>${raceButton(l.strategy)}</h3>
        <div class="sg-bar">${segs}</div><div class="sg-stops">${marks}</div></div>`;
    }).join("");
    $("bf-sg-legend").innerHTML = lines.map(l => `<span><i class="sg-sw" style="background:${COLOURS[l.strategy]}"></i>${esc(NAMES[l.strategy])}</span>`).join("");
    trace = { laps, lines: lines.map(l => {
      const lost = [0]; let at = 0, i = 0;
      for (let lap = 1; lap <= laps; lap++) {
        let t = lost[lap - 1] + (l.lapS - b.typicalLapS);
        if (i < l.stops.length && lap === at + l.stintLaps[i]) { t += l.stops[i].seconds; at += l.stintLaps[i]; i++; }
        lost.push(t);
      }
      return { name: NAMES[l.strategy], colour: COLOURS[l.strategy], lost };
    }) };
    drawTrace();
  }
  // Motion (12-15, his): charts that just appeared grow and draw in (CSS, under "enter"); a redraw after an edit doesn't.
  let entering = 0;
  function chartsEnter() {
    clearTimeout(entering);
    $("bf-sg").classList.add("enter");
    entering = setTimeout(() => $("bf-sg").classList.remove("enter"), 1200);
  }
  function drawTrace() {
    const svg = $("bf-trace");
    if (!trace || !svg.clientWidth) return;
    const W = svg.clientWidth, H = svg.clientHeight, L = 44, R = W < 560 ? 12 : 150, T = 10, B = 28, n = trace.laps;
    const max = Math.max(25, Math.ceil(Math.max(...trace.lines.map(t => t.lost[n])) / 25) * 25);
    const x = lap => L + (lap / n) * (W - L - R), y = v => T + (Math.max(0, v) / max) * (H - T - B);
    let h = "";
    for (let v = 0; v <= max; v += 25) h += `<line x1="${L}" x2="${W - R}" y1="${y(v)}" y2="${y(v)}" stroke="var(--line)"/><text x="${L - 6}" y="${y(v) + 4}" text-anchor="end">${v} s</text>`;
    for (let k = 0; k <= 6; k++) { const lap = Math.max(1, Math.round((n * k) / 6)); h += `<text x="${x(lap)}" y="${H - 8}" text-anchor="middle">${lap}</text>`; }
    for (const t of trace.lines) h += `<polyline pathLength="1" fill="none" stroke="${t.colour}" stroke-width="2" stroke-linejoin="round" points="${t.lost.map((v, i) => `${x(i)},${y(v)}`).join(" ")}"/>`;
    if (R > 100) {
      // One label per finishing time (strategies that end level share it), spaced apart, kept inside the chart.
      const ends = [];
      for (const t of [...trace.lines].sort((a, b) => a.lost[n] - b.lost[n])) {
        const last = ends[ends.length - 1];
        if (last && Math.abs(last.lost - t.lost[n]) < 0.5) last.names.push(t.name);
        else ends.push({ names: [t.name], lost: t.lost[n], y: y(t.lost[n]) });
      }
      // A label is its names, one a line, then "s lost": 16 px a line plus a gap.
      const tall = e => (e.names.length * 16) + 18;
      for (let i = 1; i < ends.length; i++) ends[i].y = Math.max(ends[i].y, ends[i - 1].y + tall(ends[i - 1]));
      for (let i = ends.length - 1, limit = H - tall(ends[ends.length - 1]); i >= 0; i--) {
        ends[i].y = Math.min(ends[i].y, limit);
        if (i > 0) limit = ends[i].y - tall(ends[i - 1]);
      }
      for (const e of ends) {
        e.names.forEach((name, k) => { h += `<text class="lab" x="${W - R + 8}" y="${e.y - 2 + (k * 16)}">${esc(name)}</text>`; });
        h += `<text x="${W - R + 8}" y="${e.y + 14 + ((e.names.length - 1) * 16)}">${e.lost.toFixed(0)} s lost</text>`;
      }
    }
    if (hover >= 0) {
      h += `<line x1="${x(hover)}" x2="${x(hover)}" y1="${T}" y2="${H - B}" stroke="var(--soft)" stroke-dasharray="3 3"/>`;
      for (const t of trace.lines) h += `<circle cx="${x(hover)}" cy="${y(t.lost[hover])}" r="5" fill="${t.colour}" stroke="var(--bg)" stroke-width="2"/>`;
    }
    svg.innerHTML = h;
    svg.dataset.l = L; svg.dataset.r = R;
  }
  function traceHover(ev) {
    const svg = $("bf-trace"), tip = $("bf-tip");
    if (!trace) return;
    const r = svg.getBoundingClientRect(), L = +svg.dataset.l, R = +svg.dataset.r;
    const lap = Math.round(((ev.clientX - r.left - L) / (r.width - L - R)) * trace.laps);
    hover = lap >= 0 && lap <= trace.laps ? lap : -1;
    drawTrace();
    tip.hidden = hover < 0;
    if (hover < 0) return;
    tip.innerHTML = `<b>Lap ${hover}</b><br>` + trace.lines.map(t => `${esc(t.name)}: ${t.lost[hover].toFixed(0)} s`).join("<br>");
    tip.style.left = Math.min(ev.clientX + 14, innerWidth - tip.offsetWidth - 8) + "px";
    tip.style.top = (ev.clientY + 14) + "px";
  }

  // His strategy (12-13): confirmed for this track and car, Soma sets the pit fuel and tyres when it calls the stop.
  // Race this on a strategy row picks and confirms at once; the fallback picker (no charts) unconfirms on a new pick.
  async function saveStrategy(strategy, confirmed) {
    const c = combos[pick];
    if (!c || !NAMES[strategy]) return;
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

  // The first open fills the boxes (a saved plan, else this track's); coming back to the tab keeps what he typed
  // (12-14, his: switching to the panel and back reset it).
  let opened = false;
  async function open() {
    try {
      if (!loaded) await loadCombos();
      await loadPlans();
      if (opened) { await draw(true); return; }
      opened = true;
      await draw(applyPlan(planFor(combos[pick])));
    } catch (e) { note(`Briefing not read: ${e.message}`); }
  }

  // Smart boxes (12-14, his: "I wanted to type 5"): on leaving one, it shows what it was read as (5 → 5:00, 93 →
  // 1:33.00); one it can't read turns amber and is left out.
  function tidy(id, read, show) {
    const el = $(id), v = el.value.trim(), s = read(v);
    el.classList.toggle("bad", !!v && !s);
    if (s) el.value = show(s);
  }
  $("bf-qend").addEventListener("change", () => tidy("bf-qend", clockS, clockText));
  $("bf-lead").addEventListener("change", () => tidy("bf-lead", lapS, lapText));
  $("bf-tank").addEventListener("change", () => tidy("bf-tank", t => { const n = Number(t); return Number.isFinite(n) && n >= 1 ? n : 0; }, n => String(n)));
  $("bf-save").addEventListener("click", () => void savePlan()); // savePlan shows its own failures in the note
  // Any input after a save: the plan on screen isn't the saved one.
  for (const id of ["bf-len", "bf-qlen", "bf-qend", "bf-lead", "bf-tank", "bf-rlaps", "bf-timed", "bf-qlaps", "bf-qtimed", "bf-qfin", "bf-qflag", "bf-dry", "bf-wet", "bf-qdn", "bf-qup"]) {
    $(id).addEventListener(id.startsWith("bf-qdn") || id.startsWith("bf-qup") ? "click" : "input", () => { dirty = true; showSaved(); });
  }
  $("bf-live").addEventListener("click", () => { follow = true; if (liveIndex() >= 0) choose(liveIndex()); });
  document.addEventListener("soma:status", e => void watch(e.detail)); // watch shows its own failures in the note
  setInterval(showNextRead, 1000);

  function showNextRead() {
    const el = $("bf-next");
    el.hidden = nextReadAt === null;
    if (nextReadAt === null) return;
    const left = Math.ceil((nextReadAt - Date.now()) / 1000);
    el.textContent = left > 0 ? `Practice read in ${left} s` : "Reading practice…";
  }
  $("bf-combo").addEventListener("input", filter);
  // Like an address bar (12-19, his: "allow clicking in the box to type"): the first click selects the text, so typing
  // replaces it; a second click puts the cursor where it lands. The list opens on typing or the arrow, not on focus.
  let firstClick = false;
  $("bf-combo").addEventListener("focus", () => { firstClick = true; $("bf-combo").select(); });
  $("bf-combo").addEventListener("mouseup", e => { if (firstClick) { e.preventDefault(); $("bf-combo").select(); } firstClick = false; });
  // mousedown with preventDefault: the box keeps focus, so its blur doesn't close the list the arrow opens.
  $("bf-open").addEventListener("mousedown", e => {
    e.preventDefault();
    if (!$("bf-list").hidden) { close(); return; }
    if (document.activeElement !== $("bf-combo")) { $("bf-combo").focus(); firstClick = false; }
    showAll();
  });
  $("bf-combo").addEventListener("blur", close);
  $("bf-combo").addEventListener("keydown", keys);
  // mousedown, not click: the box's blur would close the list before a click lands.
  $("bf-list").addEventListener("mousedown", e => {
    e.preventDefault();
    const li = e.target.closest("li[data-i]");
    if (li) choose(Number(li.dataset.i));
  });
  for (const id of ["bf-rlaps", "bf-timed", "bf-dry", "bf-wet"]) $(id).addEventListener("change", () => draw(true));
  for (const el of document.querySelectorAll('input[name="bf-sg"]')) el.addEventListener("change", () => { $("bf-confirm").checked = false; saveStrategy(el.value, false); });
  $("bf-confirm").addEventListener("change", () => saveStrategy(document.querySelector('input[name="bf-sg"]:checked')?.value ?? "fullTanks", $("bf-confirm").checked));
  $("bf-stints").addEventListener("click", e => {
    const s = e.target.closest("[data-race]")?.dataset.race;
    if (s) saveStrategy(s, !(s === chosen.strategy && chosen.confirmed));
  });
  $("bf-trace").addEventListener("pointermove", traceHover);
  $("bf-trace").addEventListener("pointerleave", () => { hover = -1; $("bf-tip").hidden = true; drawTrace(); });
  const traceSize = new ResizeObserver(drawTrace);
  traceSize.observe($("bf-trace"));
  $("bf-tank").addEventListener("input", () => { clearTimeout(typing); typing = setTimeout(() => draw(true), 400); });
  $("bf-lead").addEventListener("input", () => { clearTimeout(typing); typing = setTimeout(() => draw(true), 400); });
  $("bf-qend").addEventListener("input", () => { clearTimeout(typing); typing = setTimeout(() => draw(true), 400); });
  for (const id of ["bf-len", "bf-qlen"]) $(id).addEventListener("input", () => { if (id === "bf-qlen") qrun = null; clearTimeout(typing); typing = setTimeout(() => draw(true), 400); });
  for (const id of ["bf-qlaps", "bf-qtimed", "bf-qfin", "bf-qflag"]) $(id).addEventListener("change", () => { qrun = null; void draw(true); });
  $("bf-qdn").addEventListener("click", () => stepRun(-1));
  $("bf-qup").addEventListener("click", () => stepRun(1));
  document.querySelector('.tabs button[data-page="briefing"]').addEventListener("click", open);
  if (!document.querySelector('section[data-page="briefing"]').hidden) open();
})();
