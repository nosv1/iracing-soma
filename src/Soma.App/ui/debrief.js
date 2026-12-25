// Debrief tab (Chris, 12-18): any session he drove, test drives too, filled in from races.db. The sums are Soma's
// (DebriefSource, Debrief); this only asks and draws. No words written about the session, just its data.
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const lapTime = s => s == null ? "–" : s >= 60 ? `${Math.floor(s / 60)}:${(s % 60).toFixed(3).padStart(6, "0")}` : s.toFixed(3);
  const n = (v, d = 1) => v == null ? "–" : v.toFixed(d);
  const signed = (v, d = 2) => v == null ? "–" : `${v >= 0 ? "+" : "−"}${Math.abs(v).toFixed(d)}`;
  // view: the session's data, its map and turns (his or Soma's; edited on the Track tab).
  // Live (12-19, his: follow the live session): liveKey is the session being recorded ("" for none), live its names; follow: the picker
  // tracks it until he picks another, back on when the session changes; reads: races.db's change count last drawn;
  // stale: it changed while the tab was hidden; asking: the latest draw, so an older answer arriving late is dropped.
  let sessions = [], loaded = false, view = null, liveKey = "", live = null, follow = true, reads = null, stale = false, asking = 0;

  async function getJson(url) {
    const r = await fetch(url, { signal: AbortSignal.timeout(10000) });
    if (!r.ok) throw new Error(await r.text());
    return r.json();
  }

  const keyOf = s => `${s.recording}|${s.subsessionId}|${s.sessionNum}`;
  const hidden = () => document.querySelector('section[data-page="debrief"]').hidden;
  const when = s => new Date(s.startedUtc).toLocaleString(undefined, { weekday: "short", month: "short", day: "numeric", hour: "2-digit", minute: "2-digit" });
  const optionText = s => `${keyOf(s) === liveKey ? "Live · " : ""}${when(s)} · ${s.type}${s.testDrive ? " (test drive)" : ""} · ${s.track} · ${s.car} · ${s.laps} laps`;

  // The page's one dropdown (picker.js, 12-19): track and session type, then when, the car and laps.
  const picker = somaPicker($("db-session"), {
    label: "Session", placeholder: "Type a track, car, day or session type...", none: "No session matches",
    choose: v => { follow = v === liveKey; show(); },
  });
  // The live session is listed from the moment he joins (12-19, his: "what about the debrief?"): before races.db has a
  // lap of it, as a line of its own; its laps come in when he stops in his box, gets out, or presses Refresh.
  const NO_LAPS = "No laps from this session yet: they come in when you stop in your box after a run, get out of the car, or press Refresh.";
  const waiting = () => !!live && !sessions.some(s => keyOf(s) === liveKey);
  const liveItem = () => ({
    value: liveKey, title: `Live · ${live.track}${live.type ? ` · ${live.type}` : ""}`,
    detail: `${live.car ? `${live.car} · ` : ""}no laps yet`, box: `Live · ${live.track} · ${live.car} · no laps yet`,
  });
  const items = () => (waiting() ? [liveItem()] : []).concat(sessions.map(s => ({
    value: keyOf(s), box: optionText(s),
    title: `${keyOf(s) === liveKey ? "Live · " : ""}${s.track} · ${s.type}${s.testDrive ? " (test drive)" : ""}`,
    detail: `${when(s)} · ${s.car} · ${s.laps} laps`,
  })));

  async function loadSessions() {
    const was = picker.value;
    try { sessions = await getJson("/api/debrief/sessions"); } catch (e) { $("db-body").innerHTML = `<p class="note">${esc(e.message)}</p>`; return; }
    const has = k => k === liveKey && waiting() || sessions.some(s => keyOf(s) === k);
    // Following: the live session once races.db has it; else his pick; else the newest.
    const first = items()[0];
    const want = [follow ? liveKey : null, was].find(k => k && has(k)) ?? (first ? first.value : null);
    picker.set(items(), want);
    loaded = true; stale = false;
    show();
  }

  // At every page poll: races.db changed, or a new session started (followed again). Drawn now if the tab is open, else
  // when it opens.
  function onStatus(st) {
    const key = st.liveSession ? keyOf(st.liveSession) : "", moved = key !== liveKey;
    live = st.liveSession || null;
    if (moved) { liveKey = key; follow = true; }
    if (!moved && st.raceDbChanges === reads) return;
    reads = st.raceDbChanges;
    if (!loaded) return; // the first open loads it
    if (hidden()) { stale = true; return; }
    loadSessions();
  }

  async function show() {
    const s = sessions.find(x => keyOf(x) === picker.value), ask = ++asking;
    if (!s) { $("db-body").innerHTML = `<p class="note">${picker.value && picker.value === liveKey ? NO_LAPS : "No sessions in races.db yet."}</p>`; return; }
    try {
      const d = await getJson(`/api/debrief?rec=${encodeURIComponent(s.recording)}&sub=${s.subsessionId}&num=${s.sessionNum}`);
      const map = s.trackId > 0 ? await getJson(`/api/trackmap?id=${s.trackId}`).catch(() => null) : null;
      const turns = map ? await getJson(`/api/turns?id=${s.trackId}`).catch(() => ({ auto: [], saved: null })) : { auto: [], saved: null };
      if (ask !== asking) return; // a newer draw is under way
      view = { d, map, trackId: s.trackId, turns: turns.saved ?? turns.auto, mine: turns.saved != null };
      // A redraw of the same session keeps the tables' sideways scroll (the page's own scroll stays: same height or more).
      const scrolled = [...$("db-body").querySelectorAll(".db-scroll")].map(e => e.scrollLeft);
      $("db-body").innerHTML = facts(d) + `<div class="db-board"><div class="db-col">${lapsTable(d)}</div><div class="db-col">${runsTable(d)}${stopsTable(d)}${paceStrip(d)}</div><div class="db-col"><section class="grp" id="db-mapbox">${trackMap(view)}</section>${incidentsTable(d, view.turns)}</div></div>${sectionsTable(d)}`;
      [...$("db-body").querySelectorAll(".db-scroll")].forEach((e, i) => { e.scrollLeft = scrolled[i] ?? 0; });
    } catch (e) { if (ask === asking) $("db-body").innerHTML = `<p class="note">${esc(e.message)}</p>`; }
  }

  function facts(d) {
    const p = d.pace, burns = d.runs.map(r => r.fuelPerLapL).filter(v => v != null);
    const inc = d.incidents.length ? d.incidents[d.incidents.length - 1].total : 0;
    // Wet and dry apart (12-20, E7): with both in the session, each has its own Typical and Best.
    const paceItems = (q, tag) => [
      [`Typical${tag}`, lapTime(q.myTypicalS), q.typicalPlace && q.typicalOf > 1 ? `${q.typicalPlace} of ${q.typicalOf} · middle ${lapTime(q.classMiddleS)}` : ""],
      [`Best${tag}`, lapTime(q.myBestS), q.bestPlace && q.bestOf > 1 ? `${q.bestPlace} of ${q.bestOf} · class best ${lapTime(q.classBestS)}` : ""],
    ];
    const items = [
      ["Laps", d.laps.length],
      ...paceItems(p, d.paceWet ? ", dry" : ""),
      ...(d.paceWet ? paceItems(d.paceWet, ", wet") : []),
      ["Fuel a lap", burns.length ? `${(burns.reduce((a, b) => a + b, 0) / burns.length).toFixed(2)} L` : "–", d.tankL ? `tank ${n(d.tankL)} L` : ""],
      ["Incidents", `${inc}x`, `${d.incidents.length} times`],
    ];
    return `<div class="db-facts">${items.map(([k, v, s]) => `<div><span>${esc(k)}</span><b>${esc(v)}</b><small>${esc(s ?? "")}</small></div>`).join("")}</div>`;
  }

  // Wet and dry apart (12-20, his): a heading where the track changes, and each lap against the best of its own kind.
  function lapsTable(d) {
    const bestOf = wet => { const t = d.laps.filter(l => l.wet === wet && l.timeS > 0 && !l.pitRoad).map(l => l.timeS); return t.length ? Math.min(...t) : 0; };
    const bests = { wet: bestOf(true), dry: bestOf(false) }, mixed = d.laps.some(l => l.wet) && d.laps.some(l => !l.wet);
    let prev = null;
    const rows = d.laps.map(l => {
      const best = l.wet ? bests.wet : bests.dry, span = best * 0.04;
      const head = mixed && l.wet !== prev?.wet ? `<tr class="win"><td colspan="6">${l.wet ? "Wet" : "Dry"} track${best ? `, best ${lapTime(best)}` : ""}</td></tr>` : "";
      const burn = prev && prev.fuelL != null && l.fuelL != null && !l.pitRoad && !prev.pitRoad ? prev.fuelL - l.fuelL : null;
      const up = prev && l.incidents > prev.incidents ? `+${l.incidents - prev.incidents}` : "";
      const w = l.timeS > 0 && !l.pitRoad ? Math.max(2, Math.min(100, (l.timeS - best) / span * 100)) : 0;
      prev = l;
      return head + `<tr class="${l.pitRoad ? "pit" : ""}${l.timeS === best ? " best" : ""}"><td>${l.lap}</td><td>${l.pitRoad ? "pit" : lapTime(l.timeS)}</td>`
        + `<td class="db-bar"><i style="width:${w}%"></i></td><td>${n(l.fuelL)}</td><td>${n(burn, 2)}</td><td class="db-inc">${up}</td></tr>`;
    }).join("");
    return `<section class="grp"><h3>Laps</h3><table class="db-t"><thead><tr><th>Lap</th><th>Time</th><th>to best + 4 %</th><th>Fuel L</th><th>Used</th><th>Inc</th></tr></thead><tbody>${rows}</tbody></table></section>`;
  }

  // Sections (12-19, his): his time through each, lap by lap, under each run's windows: the run's median lap and each
  // section's median, plus the slow margin. A time over its window is marked (a mistake, not pace).
  function sectionsTable(d) {
    if (!d.sections?.length || !d.sectionLaps?.length) return "";
    const lapOf = new Map(d.laps.map(l => [l.lap, l])), secs = v => v == null ? "—" : v.toFixed(2);
    const head = `<tr><th>Lap</th>${d.sections.map(s => `<th title="${esc(`${Math.round(s.fromPct * (d.trackLengthM || 0))} to ${Math.round(s.toPct * (d.trackLengthM || 0))} m`)}">${esc(s.name)}</th>`).join("")}<th>Lap</th></tr>`;
    const body = d.sectionRuns.map(r => {
      const win = `<tr class="win"><td>${r.firstLap}–${r.lastLap}</td>${r.limitsS.map(v => `<td>≤ ${secs(v)}</td>`).join("")}<td>≤ ${r.lapLimitS ? lapTime(r.lapLimitS) : "—"}</td></tr>`;
      const rows = d.sectionLaps.filter(l => l.lap >= r.firstLap && l.lap <= r.lastLap).map(l => {
        const lap = lapOf.get(l.lap), t = lap?.timeS;
        return `<tr><td>${l.lap}</td>${l.timesS.map((v, k) => `<td class="${v != null && r.limitsS[k] != null && v > r.limitsS[k] ? "over" : ""}">${secs(v)}</td>`).join("")}`
          + `<td class="${t > 0 && r.lapLimitS && t > r.lapLimitS ? "over" : ""}">${t > 0 ? lapTime(t) : "—"}</td></tr>`;
      }).join("");
      return win + rows;
    }).join("");
    return `<section class="grp db-sections"><h3>Sections <span class="bf-hint">${d.sectionsMine ? "yours for this track" : "Soma's picks for this track, cut where your long flat-out runs end, never at the line"} (edit them on the Track tab); each run's window is its median + ${d.slowPercent} %, and a time over it is marked</span></h3>`
      + `<table class="db-t"><thead>${head}</thead><tbody>${body}</tbody></table></section>`;
  }

  // Where the fuel weight's cost came from (12-22): his fuel plans here, or the panel's placeholder.
  const fuelCostFrom = d => d.fuelCostMeasured ? "measured from your fuel plans here" : "placeholder, on the panel";

  function runsTable(d) {
    if (!d.runs.length) return "";
    const rows = d.runs.map(r => `<tr><td>${r.firstLap}–${r.lastLap}</td><td>${r.usedLaps}</td><td>${r.raceLaps}</td><td>${lapTime(r.medianS)}</td><td>${n(r.fuelPerLapL, 2)}</td><td>${signed(r.tyreCostS, 3)}</td></tr>`).join("");
    return `<section class="grp"><h3>Runs</h3><table class="db-t"><thead><tr><th>Laps</th><th>Used</th><th>Race laps</th><th>Median</th><th>L a lap</th><th title="Seconds a lap the tyres cost, fuel weight taken out at ${n(d.fuelCostSPerKg, 3)} s per kg (${fuelCostFrom(d)})">Tyres s/lap</th></tr></thead><tbody>${rows}</tbody></table>`
      + `<p class="note">Used: timed, green, not the run's first lap, within ${d.slowPercent} % of the run's median; track limits stay in. Race laps: used, no incident. Tyres: fuel weight out at ${n(d.fuelCostSPerKg, 3)} s a lap per kg (${fuelCostFrom(d)}).</p></section>`;
  }

  // The tread at the session's last reading (12-23, his): a last row when it isn't the last stop's. In a race, the set as it
  // finished; iRacing updates it in the box and when the car leaves the track.
  function treadEndRow(d, pct) {
    const end = d.treadEnd;
    const last = d.stops.length ? d.stops[d.stops.length - 1].treadLeft : null;
    if (!end || (last && end.every((v, i) => pct(v) === pct(last[i])))) return "";
    return `<tr><td title="tread at the session's last reading: after the flag in a race">End</td><td></td><td></td><td></td><td></td>${end.map(v => `<td>${pct(v)}</td>`).join("")}<td></td><td></td></tr>`;
  }

  function stopsTable(d) {
    const pct = v => v == null ? "–" : Math.round(v);
    const end = treadEndRow(d, pct);
    if (!d.stops.length && !end) return "";
    const rows = d.stops.map(s => `<tr><td>${s.lap}${s.blackFlag ? (s.stoppedS > 0 ? " · black flag" : " · black flag, drive-through") : ""}</td><td>${n(s.laneS)}</td><td>${n(s.stoppedS)}</td><td>${n(s.fuelAddedL)}</td><td>${s.tyresChanged}</td>${s.treadLeft.map(v => `<td>${pct(v)}</td>`).join("")}<td>${s.repairS > 0 ? n(s.repairS) : ""}</td><td>${s.optRepairS > 0 ? (s.optRepairDoneS != null ? `${n(s.optRepairDoneS)} of ${n(s.optRepairS)}` : n(s.optRepairS)) : ""}</td></tr>`).join("") + end;
    return `<section class="grp"><h3>Stops</h3><div class="db-scroll"><table class="db-t"><thead><tr><th>Lap</th><th title="seconds on pit road">Lane s</th><th title="seconds stopped in the box">Stop s</th><th>Fuel L</th><th>Tyres</th><th title="tread left, %">LF %</th><th>RF %</th><th>LR %</th><th>RR %</th><th title="required repairs">Repair s</th><th title="optional repairs done of those on offer (iRacing keeps what's done for the next stop)">Optional s</th></tr></thead><tbody>${rows}</tbody></table></div></section>`;
  }

  function paceStrip(d) {
    return strip(d.pace, d.paceWet ? "Class typical laps, dry" : "Class typical laps") + (d.paceWet ? strip(d.paceWet, "Class typical laps, wet") : "");
  }

  // The strip and the board read the same rows (12-22, his: "show it as a leaderboard, i do like the graph display too").
  function strip(p, title) {
    const t = p.board.map(r => r.typicalS);
    if (t.length < 2 || p.myTypicalS == null) return "";
    const lo = Math.min(t[0], p.myTypicalS), hi = Math.max(t[t.length - 1], p.myTypicalS), x = v => ((v - lo) / (hi - lo || 1) * 100).toFixed(2);
    return `<section class="grp"><h3>${esc(title)}</h3><div class="db-strip">${p.board.map(r => `<i style="left:${x(r.typicalS)}%" title="${esc(r.name)} ${lapTime(r.typicalS)}"></i>`).join("")}`
      + `<i class="mid" style="left:${x(p.classMiddleS)}%"></i><i class="me" style="left:${x(p.myTypicalS)}%"></i></div>`
      + `<div class="db-ax"><span>${lapTime(lo)}</span><span>you ${lapTime(p.myTypicalS)} (${signed(p.myTypicalS - p.classMiddleS)} to the middle)</span><span>${lapTime(hi)}</span></div>${board(p)}</section>`;
  }

  // Quickest typical first; the gap is to the top's typical; his row marked.
  function board(p) {
    const top = p.board[0].typicalS;
    const rows = p.board.map((r, i) => `<tr${r.me ? ` class="best"` : ""}><td>${i + 1}</td><td>${esc(r.name)}</td><td>${lapTime(r.typicalS)}</td>`
      + `<td>${i ? signed(r.typicalS - top, 3) : ""}</td><td>${lapTime(r.bestS)}</td><td>${r.laps}</td></tr>`).join("");
    return `<div class="db-scroll"><table class="db-t"><thead><tr><th>#</th><th>Driver</th><th title="the median of their green laps">Typical</th>`
      + `<th title="to the quickest typical">Gap</th><th>Best</th><th title="green laps counted">Laps</th></tr></thead><tbody>${rows}</tbody></table></div>`;
  }

  // The track (12-18, his): Soma's traced outline, the line marked, every incident a red dot where it happened.
  function trackMap(v) {
    const { d, map } = v;
    if (!map || !map.points || map.points.length < 10) return `<h3>Track</h3><p class="note">No map of this track yet: Soma traces one from a clean lap.</p>`;
    const pts = map.points, xs = pts.map(p => p[0]), ys = pts.map(p => p[1]);
    const x0 = Math.min(...xs), y0 = Math.min(...ys), w = Math.max(...xs) - x0 || 1, h = Math.max(...ys) - y0 || 1, pad = Math.max(w, h) * 0.06;
    const at = pct => pts[Math.min(pts.length - 1, Math.max(0, Math.round(((pct % 1) + 1) % 1 * pts.length)))];
    const path = pts.map((p, i) => `${i ? "L" : "M"}${p[0].toFixed(1)} ${p[1].toFixed(1)}`).join("") + "Z";
    const r = Math.max(w, h) / 90, s0 = pts[0];
    const dots = d.incidents.map(i => { const p = at(i.lapPct); return `<circle cx="${p[0].toFixed(1)}" cy="${p[1].toFixed(1)}" r="${(r * (1 + 0.4 * (i.added - 1))).toFixed(1)}"><title>lap ${i.lap}, +${i.added}</title></circle>`; }).join("");
    const labels = v.turns.map((t, k) => { const p = at(t); return `<g class="db-turn" data-turn="${k}"><circle cx="${p[0].toFixed(1)}" cy="${p[1].toFixed(1)}" r="${(r * 2.2).toFixed(1)}"/><text x="${p[0].toFixed(1)}" y="${p[1].toFixed(1)}" font-size="${(r * 2.4).toFixed(1)}">${k + 1}</text></g>`; }).join("");
    return `<h3>Track</h3><p class="note">${v.turns.length} turns, ${v.mine ? "yours" : "Soma's picks"} (edit them on the Track tab).</p><svg class="db-map" id="db-map" viewBox="${(x0 - pad).toFixed(1)} ${(y0 - pad).toFixed(1)} ${(w + 2 * pad).toFixed(1)} ${(h + 2 * pad).toFixed(1)}" role="img" aria-label="Track map with ${d.incidents.length} incidents">`
      + `<path d="${path}" class="db-road" style="stroke-width:${(r * 1.2).toFixed(1)}"/><rect x="${(s0[0] - r).toFixed(1)}" y="${(s0[1] - r).toFixed(1)}" width="${(2 * r).toFixed(1)}" height="${(2 * r).toFixed(1)}" class="db-sf"><title>Start/finish</title></rect><g>${labels}</g><g class="db-incs">${dots}</g></svg>`;
  }

  // A place by its turns (his, 12-19 and 12-23: "showing meters instead of turn or straights"): within 100 m of a turn's
  // marker it's that turn; on a straight, by the nearer end, "exit of T3" or "entry to T4". Metres from the line without
  // turns or a length.
  const NEAR_TURN_M = 100;
  function placeName(pct, turns, lengthM) {
    if (!lengthM || !turns || !turns.length) return lengthM ? `${Math.round(pct * lengthM / 10) * 10} m` : `${Math.round(pct * 100)} %`;
    const order = turns.map((t, k) => ({ t, k })).sort((a, b) => a.t - b.t);
    const gapM = t => Math.min(Math.abs(pct - t), 1 - Math.abs(pct - t)) * lengthM;
    const near = order.reduce((best, x) => gapM(x.t) < gapM(best.t) ? x : best, order[0]);
    if (gapM(near.t) <= NEAR_TURN_M) return `T${near.k + 1}`;
    const behind = [...order].reverse().find(x => x.t <= pct) ?? order[order.length - 1];
    const ahead = order.find(x => x.t > pct) ?? order[0];
    const span = t => (((t % 1) + 1) % 1) * lengthM; // metres forward from pct to t, over the line
    return span(ahead.t - pct) <= span(pct - behind.t) ? `entry to T${ahead.k + 1}` : `exit of T${behind.k + 1}`;
  }

  function incidentsTable(d, turns) {
    if (!d.incidents.length) return "";
    const m = pct => placeName(pct, turns, d.trackLengthM);
    // Grouped by place (his, 12-18: where to look on track): incidents within 2 % of the lap of each other, most first.
    const places = [];
    for (const i of [...d.incidents].sort((a, b) => a.lapPct - b.lapPct)) {
      const last = places[places.length - 1];
      if (last && i.lapPct - last.at[last.at.length - 1].lapPct <= 0.02) last.at.push(i); else places.push({ at: [i] });
    }
    places.sort((a, b) => b.at.length - a.at.length || a.at[0].lapPct - b.at[0].lapPct);
    const mid = g => g.at[Math.floor(g.at.length / 2)].lapPct;
    const rows = places.map(g => `<tr><td>${m(mid(g))}</td><td>${g.at.length}</td><td>${g.at.reduce((a, i) => a + i.added, 0)}x</td><td>${[...g.at].sort((a, b) => a.lap - b.lap).map(i => i.lap).join(", ")}</td></tr>`).join("");
    return `<section class="grp"><h3>Incidents</h3><div class="db-lap">${d.incidents.map(i => `<i style="left:${(i.lapPct * 100).toFixed(1)}%" title="lap ${i.lap}, ${m(i.lapPct)}"></i>`).join("")}</div>`
      + `<table class="db-t"><thead><tr><th title="within 100 m of a turn's marker: that turn; on a straight, its nearer end">Where</th><th>Times</th><th>Added</th><th>Laps</th></tr></thead><tbody>${rows}</tbody></table></section>`;
  }

  document.addEventListener("soma:status", e => onStatus(e.detail));
  const tab = document.querySelector('.tabs button[data-page="debrief"]');
  tab.addEventListener("click", () => { if (!loaded || stale) loadSessions(); });
  if (!document.querySelector('section[data-page="debrief"]').hidden) loadSessions();
})();
