// Debrief tab (Chris, 12-18): any session he drove, test drives too, filled in from races.db, the weather from its recording. The sums are Soma's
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

  async function getJson(url, ms = 10000) {
    const r = await fetch(url, { signal: AbortSignal.timeout(ms) });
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
      // The weather is asked for once the rest is drawn: it's read from the recording, a few seconds the first time. A redraw of
      // the same session keeps the last one until then.
      const key = keyOf(s), kept = view && view.key === key ? view.w : undefined;
      view = { key, d, map, trackId: s.trackId, turns: turns.saved ?? turns.auto, mine: turns.saved != null, w: kept };
      draw(view);
      askVersus(view);
      const w = await getJson(`/api/debrief/weather?rec=${encodeURIComponent(s.recording)}&sub=${s.subsessionId}&num=${s.sessionNum}`, 60000)
        .catch(e => ({ error: e.message }));
      if (ask !== asking) return;
      view.w = w;
      draw(view);
    } catch (e) { if (ask === asking) $("db-body").innerHTML = `<p class="note">${esc(e.message)}</p>`; }
  }

  // His laps against another driver's (12-25, his: "overlay that with a driver of choice ... how these paces change during the race, me
  // compared to them"). rival: who he wants, "" the class's best finisher but him, "none" nobody, else a name, looked for again in the next
  // session he opens (the best finisher when that driver isn't in it). vs: the answer drawn; later: a draw held while he's in the box.
  let rival = "", vs = null, vsAsk = 0, later = null;
  const vsHost = document.createElement("span");
  vsHost.id = "db-rival";
  const vsPicker = somaPicker(vsHost, {
    label: "Driver to lay your laps against", placeholder: "Type a name or a place...", none: "No driver matches",
    choose: v => { rival = v === "none" ? "none" : view.d.rivals.find(r => String(r.carIdx) === v)?.name ?? ""; askVersus(view); },
  });
  vsPicker.box.addEventListener("blur", () => { if (later) { const v = later; later = null; draw(v); } });
  const rivalOf = d => rival === "none" ? null : d.rivals.find(r => r.name === rival) ?? d.rivals[0] ?? null;
  const placed = r => `${r.place ? `P${r.place} ` : ""}${r.name}`;

  async function askVersus(v) {
    const r = rivalOf(v.d), ask = ++vsAsk;
    vsPicker.set([{ value: "none", title: "Nobody", detail: "your laps alone" },
      ...v.d.rivals.map(x => ({ value: String(x.carIdx), title: placed(x), detail: `${x.laps} ${x.laps === 1 ? "lap" : "laps"}` }))], r ? String(r.carIdx) : "none");
    if (!r) { vs = null; drawLaps(v); return; }
    const [rec, sub, num] = v.key.split("|");
    try {
      const got = await getJson(`/api/debrief/against?rec=${encodeURIComponent(rec)}&sub=${sub}&num=${num}&car=${r.carIdx}`);
      if (ask !== vsAsk || view.key !== v.key) return; // a newer pick or session
      vs = { ...got, key: v.key };
    } catch (e) { if (ask !== vsAsk) return; vs = { key: v.key, error: e.message }; }
    drawLaps(view);
  }

  // The Laps panel under its picker: how the two paces go through the session, then lap by lap.
  function drawLaps(v) {
    const w = v.w && !v.w.error ? v.w : null, shown = vs && vs.key === v.key ? vs : null, box = $("db-laps");
    if (!box) return;
    const scrolled = box.querySelector(".db-scroll")?.scrollLeft ?? 0;
    const trio = trioScale(v.d) ? `<button type="button" class="db-trio-open">Lap time, fuel and tread chart</button><dialog class="db-trio" aria-label="Lap time, fuel and tread"></dialog>` : "";
    box.innerHTML = trio + (shown ? shown.error ? `<p class="note">${esc(shown.error)}</p>` : versusChart(shown) : "") + placeChart(v.d, shown && !shown.error ? shown : null) + lapsTable(v.d, w, shown && !shown.error ? shown : null);
    box.querySelector(".db-scroll").scrollLeft = scrolled;
    if (shown && !shown.error) hoverVersus(box, shown);
    hoverPlaces(box, v.d, shown && !shown.error ? shown : null);
    trioButton(box, v.d);
  }

  function draw(v) {
    if (vsPicker.busy) { later = v; return; } // a redraw would close the list he's in
    const d = v.d, w = v.w && !v.w.error ? v.w : null;
    // A redraw of the same session keeps the tables' sideways scroll (the page's own scroll stays: same height or more).
    const scrolled = [...$("db-body").querySelectorAll(".db-scroll")].map(e => e.scrollLeft);
    $("db-body").innerHTML = facts(d, v.w) + `<div class="db-board"><div class="db-col"><section class="grp"><h3>Laps</h3><div class="db-vs-pick"${d.rivals.length ? "" : " hidden"}><b>Against</b><span id="db-rival-slot"></span></div><div id="db-laps"></div></section></div><div class="db-col">${runsTable(d, w)}${stopsTable(d)}${paceStrip(d)}${outTable(d)}</div><div class="db-col"><section class="grp" id="db-mapbox">${trackMap(v, w)}</section>${incidentsTable(d, v.turns)}</div></div>${sectionsTable(d, w)}`;
    $("db-rival-slot").replaceWith(vsHost);
    drawLaps(v);
    [...$("db-body").querySelectorAll(".db-scroll")].forEach((e, i) => { e.scrollLeft = scrolled[i] ?? 0; });
  }

  // The weather's words are the tiles' (tiles.js, the briefing's too); the map's arrow points where the wind blows.
  const { whole, from, windText, point } = somaTiles;
  function weatherItems(w) {
    return w && !w.error ? somaTiles.weather(w)
      : [["Weather", w === undefined ? "…" : "–", w === undefined ? "reading the recording" : w ? w.error : "you never drove in this session"]];
  }
  // What the car meets in a section (12-25, his OK): head or tail first, it changes his speed, then the side wind, smaller. Showing only the
  // bigger read "cross 19" in both halves of Michigan: a tail wind in one, a head wind in the other.
  function sectionWind(s) {
    if (!s) return "—";
    const along = whole(s.alongKmh), across = whole(s.acrossKmh);
    if (along === 0 && across === 0) return "calm";
    return [along === 0 ? "" : `${along > 0 ? "head" : "tail"} ${Math.abs(along)}`, across === 0 ? "" : `<small>side ${across}</small>`].filter(Boolean).join(" \u00b7 ");
  }

  // "from P9 · of 20"; with other classes, his place over all of them too.
  const finishText = f => somaTiles.join([f.started ? `from P${f.started}` : "", `of ${f.of}`, f.overall ? `P${f.overall} overall` : ""]);
  // The iRating line (12-25, his: where it was against where he finished): the last place that still gains.
  const ratingText = (r, f) => somaTiles.join([r.change != null ? `${somaTiles.points(r.change)} est.` : "", r.strengthOfField ? `field ${r.strengthOfField}` : "",
    somaTiles.line(r.line, f?.of ?? Infinity) + (!f || r.line < 1 || r.line >= f.of ? "" : f.place > r.line ? `, ${f.place - r.line} short` : f.place < r.line ? `, ${r.line - f.place} to spare` : ", just made it")]);
  const fieldText = i => { const more = i.others - i.fewer - i.same; return `field's middle ${i.middle}x, ${more ? `${more} of ${i.others}` : "nobody"} had more`; };
  // Qualifying against his race pace on the same kind of track, wet or dry; nothing to hold it against when the race had none of it.
  function qualifyingText(d, q) {
    const wetRace = d.laps.length > 0 && d.laps.every(l => l.wet), pace = q.wet ? d.paceWet ?? (wetRace ? d.pace : null) : wetRace ? null : d.pace;
    const gap = pace?.myTypicalS == null ? null : pace.myTypicalS - q.bestS;
    return [`${q.place} of ${q.of}`, !pace ? `${q.wet ? "wet" : "dry"}, the race wasn't` : gap == null ? "" : `typical race lap ${Math.abs(gap).toFixed(2)} ${gap < 0 ? "quicker" : "slower"}`].filter(Boolean).join(" \u00b7 ");
  }
  function facts(d, weather) {
    const p = d.pace, burns = d.runs.map(r => r.fuelPerLapL).filter(v => v != null);
    const inc = d.incidentsTotal ?? 0; // the session's count, or the last logged when higher (01-02: the log misses a count he started with)
    // Wet and dry apart (12-20, E7): with both in the session, each has its own Typical and Best.
    const paceItems = (q, tag) => [
      [`Typical${tag}`, lapTime(q.myTypicalS), q.typicalPlace && q.typicalOf > 1 ? `${q.typicalPlace} of ${q.typicalOf} · middle ${lapTime(q.classMiddleS)}` : ""],
      [`Best${tag}`, lapTime(q.myBestS), q.bestPlace && q.bestOf > 1 ? `${q.bestPlace} of ${q.bestOf} · class best ${lapTime(q.classBestS)}` : ""],
    ];
    const race = d.race, yellow = d.laps.filter(l => l.caution).length;
    const top = [
      ...(d.finish ? [["Finished", `P${d.finish.place}`, finishText(d.finish)]] : []),
      ...(race?.rating ? [["iRating", race.rating.mine, ratingText(race.rating, d.finish)]] : []),
      ["Laps", d.laps.length, race ? `${d.laps.length - yellow} green, ${yellow} caution` : ""],
      ...(race?.qualifying ? [["Qualifying", lapTime(race.qualifying.bestS), qualifyingText(d, race.qualifying)]] : []),
      ...paceItems(p, d.paceWet ? ", dry" : ""),
      ...(d.paceWet ? paceItems(d.paceWet, ", wet") : []),
    ], rest = [
      ["Fuel a lap", burns.length ? `${(burns.reduce((a, b) => a + b, 0) / burns.length).toFixed(2)} L` : "–", d.tankL ? `tank ${n(d.tankL)} L` : ""],
      ["Incidents", `${inc}x`, [`${d.incidents.length} ${d.incidents.length === 1 ? "time" : "times"}`, race?.fieldIncidents ? fieldText(race.fieldIncidents) : ""].filter(Boolean).join(" \u00b7 ")],
      ...weatherItems(weather),
    ];
    return somaTiles.rows(top, rest);
  }

  // Wet and dry apart (12-20, his): a heading where the track changes, and each lap against the best of its own kind.
  // Against a driver, two more columns: the lap he was on at the time, and the two lap times apart. His lap is a tick on the bar.
  function lapsTable(d, w, against) {
    const beside = new Map((against?.rows ?? []).map(r => [r.lap, r])), kinds = new Map((against?.mine ?? []).map(l => [l.lap, l])), wide = against ? 12 : 10;
    const tyresOf = new Map((d.tyres ?? []).map(t => [t.lap, t]));
    const weatherOf = new Map((w?.laps ?? []).map(l => [l.lap, l]));
    const bestOf = wet => { const t = d.laps.filter(l => l.wet === wet && l.timeS > 0 && !l.pitRoad).map(l => l.timeS); return t.length ? Math.min(...t) : 0; };
    const bests = { wet: bestOf(true), dry: bestOf(false) }, mixed = d.laps.some(l => l.wet) && d.laps.some(l => !l.wet);
    // The bars start at the quicker of the two bests, so a quicker driver's tick isn't stuck at the left edge.
    const theirBest = !mixed && against ? Math.min(...against.theirs.filter(l => l.pace).map(l => l.timeS)) : Infinity;
    let prev = null;
    const rows = d.laps.map(l => {
      const best = l.wet ? bests.wet : bests.dry, zero = Math.min(best, theirBest), span = zero * 0.04;
      const head = mixed && l.wet !== prev?.wet ? `<tr class="win"><td colspan="${wide}">${l.wet ? "Wet" : "Dry"} track${best ? `, best ${lapTime(best)}` : ""}</td></tr>` : "";
      const burn = prev && prev.fuelL != null && l.fuelL != null && !l.pitRoad && !prev.pitRoad ? prev.fuelL - l.fuelL : null;
      const up = prev && l.incidents > prev.incidents ? `+${l.incidents - prev.incidents}` : "";
      const w = l.timeS > 0 && !l.pitRoad ? Math.max(2, Math.min(100, (l.timeS - zero) / span * 100)) : 0;
      prev = l;
      return head + `<tr class="${l.pitRoad ? "pit" : ""}${l.timeS === best ? " best" : ""}"><td>${l.lap}</td><td>${l.pitRoad ? "pit" : lapTime(l.timeS)}</td>`
        + `${against ? versusCells(beside.get(l.lap), kinds.get(l.lap)) : ""}<td class="db-bar"><div><i style="width:${w}%"></i>${against ? versusTick(beside.get(l.lap), zero, span) : ""}</div></td><td>${n(l.fuelL)}</td><td>${n(burn, 2)}</td>${lapTyres(tyresOf.get(l.lap))}<td class="db-inc">${up}</td>${lapWeather(weatherOf.get(l.lap))}</tr>`;
    }).join("");
    const versusHead = against ? `<th title="${esc(against.rival.name)}'s lap at the same moment; the small number is its lap when it isn't yours">${esc(shortName(against.rival.name))}</th><th title="Your lap time less theirs: + you were slower, − you were quicker">You ±</th>` : "";
    return `<div class="db-scroll"><table class="db-t db-laps-t"><thead><tr><th>Lap</th><th>Time</th>${versusHead}<th class="db-bar" title="how far the lap was off ${mixed ? "your best on that track, wet or dry" : against ? "the best lap of you both" : "your best"}: a full bar is 4 % or more${against ? "; the tick is theirs" : ""}">Off best</th><th title="litres in the tank at the end of the lap">Fuel</th><th title="litres the lap used">Used</th><th title="laps on this set of tyres, this one included; new: a new set went on before it. Told by the tread readings, not by a stop: a stop can be fuel only">Set</th><th title="tread left on the most worn tyre at the end of the lap, %: a straight line between iRacing's readings (in the box, and when you leave the track); – after the last reading">Tread %</th><th title="incident points on the lap">Inc</th><th title="the track's temperature, on average over the lap">°C</th><th title="km/h, and where the wind came from, on average over the lap; ~ from all over">Wind</th></tr></thead><tbody>${rows}</tbody></table></div>`;
  }
  // His tyres on a lap (12-28, his: "just because I pit doesn't mean I took new tires"): laps on the set, "new" where one went on, and
  // the tread left on the most worn tyre, with each tyre's in the hint.
  const TYRES = ["LF", "RF", "LR", "RR"];
  function lapTyres(t) {
    if (!t) return "<td>–</td><td>–</td>";
    const set = t.newTyres === 4 ? "new" : t.newTyres ? `${t.newTyres} new` : t.lapsOnSet;
    const each = t.tyres.map((v, i) => `${TYRES[i]} ${v == null ? "–" : Math.round(v)}`).join(" \u00b7 ");
    const hint = t.treadPct == null ? "no reading after this lap yet" : each + (t.assumed ? "; the set taken as new: no reading before your first lap" : "");
    return `<td title="${t.lapsOnSet} ${t.lapsOnSet === 1 ? "lap" : "laps"} on the set">${set}</td><td title="${esc(hint)}">${t.treadPct == null ? "–" : Math.round(t.treadPct)}</td>`;
  }
  const shortName = name => { const w = name.replace(/\d+$/, "").trim().split(/\s+/).filter((x, i) => i === 0 || !/^(jr|sr|i{1,3}|iv|v)\.?$/i.test(x)); return w[w.length - 1] || name; };
  // Why a lap isn't pace, in a word; "" when it is.
  const notPace = l => !l ? "" : l.pitRoad ? "pit" : l.caution ? "caution" : !(l.timeS > 0) ? "no time" : l.stintLap < 2 ? "first lap" : "";
  function versusCells(r, mine) {
    const t = r?.theirs;
    if (!t) return `<td>–</td><td></td>`;
    const why = notPace(mine) || notPace(t);
    return `<td class="db-their">${notPace(t) === "pit" ? "pit" : lapTime(t.timeS)}${t.lap !== r.lap ? ` <small title="their lap ${t.lap}">L${t.lap}</small>` : ""}</td><td${why ? ` class="db-why"` : ""}>${why || signed(r.gapS)}</td>`;
  }
  const versusTick = (r, best, span) => r?.theirs?.timeS > 0 && !notPace(r.theirs) && best
    ? `<b style="left:${Math.max(0, Math.min(100, (r.theirs.timeS - best) / span * 100))}%"></b>` : "";

  // Both lap times over the session's clock (one time axis, lower is quicker), so a lap down doesn't shift one against the other. Only
  // pace laps are joined; pit and caution laps are marked at the foot. A lap far off both typicals sits at the top edge as an arrow.
  const VS = { w: 480, h: 230, l: 44, r: 10, t: 16, b: 40 };
  // How far up a lap-time chart goes, from its pace laps sorted quickest first: past the slowest normal lap, so one far off
  // doesn't squash the rest (it sits at the top edge as an arrow).
  function paceRange(pace) {
    const low = pace[0], mid = pace[Math.floor(pace.length / 2)], wide = pace[Math.floor(pace.length * 0.95)];
    const high = Math.min(pace[pace.length - 1], Math.max(wide, mid + (mid - low)) + (mid - low) * 0.25), pad = Math.max((high - low) * 0.06, 0.01);
    return { low: low - pad, high: high + pad };
  }
  function versusScale(v) {
    const pace = [...v.mine, ...v.theirs].filter(l => l.pace).map(l => l.timeS).sort((a, b) => a - b);
    if (pace.length < 4 || !v.mine.length) return null;
    const { low, high } = paceRange(pace), from = v.mine[0].atS - (v.mine[0].timeS ?? 0), to = v.mine[v.mine.length - 1].atS;
    return { low, high, from, to,
      x: at => VS.l + (at - from) / Math.max(1, to - from) * (VS.w - VS.l - VS.r),
      y: s => VS.t + (1 - (Math.min(s, high) - low) / (high - low)) * (VS.h - VS.t - VS.b) };
  }
  function versusChart(v) {
    const s = versusScale(v), who = shortName(v.rival.name);
    if (!s) return `<p class="note">Not enough laps at pace to compare.</p>`;
    const inside = v.theirs.filter(l => l.atS > s.from && l.atS <= s.to + 1);
    const line = laps => {
      let d = "", up = false;
      for (const l of laps) { if (!l.pace) { up = false; continue; } d += `${up ? "L" : "M"}${s.x(l.atS).toFixed(1)} ${s.y(l.timeS).toFixed(1)}`; up = true; }
      return d;
    };
    // An arrow has a wider spot to point at, which reads out that lap.
    const dots = (laps, cls, name) => laps.filter(l => l.pace).map((l, i, all) => l.timeS > s.high ? `<path class="${cls}" d="M${s.x(l.atS).toFixed(1)} ${VS.t - 5}l4.5 8h-9z"/>`
      + `<circle class="db-vs-spot" cx="${s.x(l.atS).toFixed(1)}" cy="${VS.t}" r="11" data-said="${esc(`Lap ${l.lap}: ${name} ${lapTime(l.timeS)}, slower than the chart goes.`)}"/>`
      : all.length <= 40 ? `<circle class="${cls}" cx="${s.x(l.atS).toFixed(1)}" cy="${s.y(l.timeS).toFixed(1)}" r="2.6"/>` : "").join("");
    const foot = VS.h - VS.b, pits = (laps, y, cls) => laps.filter(l => l.pitRoad).map(l => `<rect class="${cls}" x="${(s.x(l.atS) - 3).toFixed(1)}" y="${y}" width="6" height="6"/>`).join("");
    const slow = v.mine.filter(l => l.caution).map(l => { const a = s.x(l.atS - (l.timeS ?? 0)), b = s.x(l.atS); return `<rect class="db-vs-caution" x="${a.toFixed(1)}" y="${VS.t}" width="${Math.max(1, b - a).toFixed(1)}" height="${foot - VS.t}"/>`; }).join("");
    const step = [0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 20].find(k => (s.high - s.low) / k <= 5) ?? 60, ticks = [];
    for (let k = Math.ceil(s.low / step); k * step <= s.high && ticks.length < 8; k++) ticks.push(k * step);
    const label = t => t >= 60 ? `${Math.floor(t / 60)}:${(t % 60).toFixed(step < 1 ? 1 : 0).padStart(step < 1 ? 4 : 2, "0")}` : t.toFixed(step < 0.1 ? 2 : step < 1 ? 1 : 0);
    const every = Math.max(1, Math.ceil(v.mine.length / 8)), laps = v.mine.filter((l, i) => i % every === every - 1);
    // The marks on this chart, each drawn in the key as it is there (12-25, his: "arrows and squares. Well, I don't know what they mean").
    const both = [...v.mine, ...inside], marks = [
      both.some(l => l.pace && l.timeS > s.high) && ['<path d="M7 1l6 11H1z"/>', "slower than the chart"],
      both.some(l => l.pitRoad) && ['<rect x="2" y="2" width="10" height="10"/>', "pit lap"],
      slow && ['<rect class="db-vs-caution" width="14" height="14"/>', "caution"],
    ].filter(Boolean);
    return `<div class="db-vs-key"><span><i class="me"></i>You</span><span><i class="them"></i>${esc(placed(v.rival))}</span>${marks.map(([shape, name]) => `<span class="mark"><svg viewBox="0 0 14 14" aria-hidden="true">${shape}</svg>${name}</span>`).join("")}</div>`
      + `<svg class="db-vs" viewBox="0 0 ${VS.w} ${VS.h}" role="img" aria-label="${esc(`Lap times through the session, you and ${v.rival.name}; the numbers are in the tables below`)}">${slow}`
      + ticks.map(t => `<line class="db-vs-grid" x1="${VS.l}" x2="${VS.w - VS.r}" y1="${s.y(t).toFixed(1)}" y2="${s.y(t).toFixed(1)}"/><text x="${VS.l - 6}" y="${(s.y(t) + 4).toFixed(1)}" text-anchor="end">${label(t)}</text>`).join("")
      + laps.map(l => `<text x="${s.x(l.atS).toFixed(1)}" y="${VS.h - 8}" text-anchor="middle">${l.lap}</text>`).join("") + `<text x="${VS.l - 6}" y="${VS.h - 8}" text-anchor="end">Lap</text>`
      + `<path class="db-vs-line them" d="${line(inside)}"/><path class="db-vs-line me" d="${line(v.mine)}"/>${dots(inside, "them", who)}${dots(v.mine, "me", "you")}`
      + pits(v.mine, foot + 3, "me") + pits(inside, foot + 11, "them") + `<line class="db-vs-at" y1="${VS.t}" y2="${foot}" hidden/></svg>`
      + `<p class="db-vs-read" aria-live="off">Lower is quicker. Point at a lap for its times.</p>${versusParts(v, who)}`;
  }

  // His place in class at the end of each lap (12-25, his), on the lap chart's clock, from where he started; the picked driver's beside it.
  const PL = { w: 480, h: 190, l: 44, r: 10, t: 12, b: 40 };
  function placeScale(d, v) {
    const mine = d.race?.places ?? [], had = mine.filter(p => p.place);
    if (had.length < 2) return null;
    const from = mine[0].atS - (d.laps.find(l => l.lap === mine[0].lap)?.timeS ?? 0), to = mine[mine.length - 1].atS;
    const theirs = (v?.theirPlaces ?? []).filter(p => p.place && p.atS > from && p.atS <= to + 1), start = d.finish?.started ?? null;
    const all = [...had, ...theirs].map(p => p.place).concat(start ?? []), high = Math.min(...all), low = Math.max(...all, high + 3);
    return { mine, had, theirs, start, high, low,
      x: at => PL.l + (at - from) / Math.max(1, to - from) * (PL.w - PL.l - PL.r),
      y: p => PL.t + (p - high) / (low - high) * (PL.h - PL.t - PL.b) };
  }
  function placeChart(d, v) {
    const s = placeScale(d, v);
    if (!s) return "";
    const foot = PL.h - PL.b, at = p => `${s.x(p.atS).toFixed(1)} ${s.y(p.place).toFixed(1)}`, lapOf = new Map(d.laps.map(l => [l.lap, l]));
    const mine = (s.start ? `M${PL.l} ${s.y(s.start).toFixed(1)}L` : "M") + s.had.map(at).join("L"), theirs = s.theirs.length ? "M" + s.theirs.map(at).join("L") : "";
    const slow = s.mine.filter(p => lapOf.get(p.lap)?.caution).map(p => { const a = s.x(p.atS - (lapOf.get(p.lap).timeS ?? 0)), b = s.x(p.atS); return `<rect class="db-vs-caution" x="${a.toFixed(1)}" y="${PL.t}" width="${Math.max(1, b - a).toFixed(1)}" height="${foot - PL.t}"/>`; }).join("");
    const pits = s.mine.filter(p => lapOf.get(p.lap)?.pitRoad).map(p => `<rect class="me" x="${(s.x(p.atS) - 3).toFixed(1)}" y="${foot + 5}" width="6" height="6"/>`).join("");
    const step = [1, 2, 5, 10, 20].find(k => (s.low - s.high) / k <= 5) ?? 50, ticks = [s.high];
    for (let p = Math.ceil((s.high + step * 0.6) / step) * step; p <= s.low && ticks.length < 8; p += step) ticks.push(p);
    const every = Math.max(1, Math.ceil(s.mine.length / 8)), laps = s.mine.filter((p, i) => i % every === every - 1);
    const dots = s.had.length <= 40 ? s.had.map(p => `<circle class="me" cx="${s.x(p.atS).toFixed(1)}" cy="${s.y(p.place).toFixed(1)}" r="2.6"/>`).join("") : "";
    const marks = [pits && ['<rect x="2" y="2" width="10" height="10"/>', "pit lap"], slow && ['<rect class="db-vs-caution" width="14" height="14"/>', "caution"]].filter(Boolean);
    return `<h4 class="db-pl-h">Place by lap</h4><div class="db-vs-key"><span><i class="me"></i>You</span>${theirs ? `<span><i class="them"></i>${esc(placed(v.rival))}</span>` : ""}${marks.map(([shape, name]) => `<span class="mark"><svg viewBox="0 0 14 14" aria-hidden="true">${shape}</svg>${name}</span>`).join("")}</div>`
      + `<svg class="db-vs db-pl" viewBox="0 0 ${PL.w} ${PL.h}" role="img" aria-label="${esc(`Your place in class by lap. ${placeSaid(d, s)}`)}">${slow}`
      + ticks.map(p => `<line class="db-vs-grid" x1="${PL.l}" x2="${PL.w - PL.r}" y1="${s.y(p).toFixed(1)}" y2="${s.y(p).toFixed(1)}"/><text x="${PL.l - 6}" y="${(s.y(p) + 4).toFixed(1)}" text-anchor="end">P${p}</text>`).join("")
      + laps.map(p => `<text x="${s.x(p.atS).toFixed(1)}" y="${PL.h - 8}" text-anchor="middle">${p.lap}</text>`).join("") + `<text x="${PL.l - 6}" y="${PL.h - 8}" text-anchor="end">Lap</text>`
      + `${theirs ? `<path class="db-vs-line them" d="${theirs}"/>` : ""}<path class="db-vs-line me" d="${mine}"/>${dots}${pits}<line class="db-vs-at" y1="${PL.t}" y2="${foot}" hidden/></svg>`
      + `<p class="db-vs-read db-pl-read" aria-live="off">${esc(placeSaid(d, s))}</p>`;
  }
  // Cars can pass him after his last crossing (parked, or beaten to the flag), so the finish is said apart when it's another place.
  function placeSaid(d, s) {
    const best = Math.min(...s.had.map(p => p.place)), first = s.had.find(p => p.place === best), last = s.had[s.had.length - 1];
    return `${s.start ? `Started P${s.start}, best` : "Best"} P${best} on lap ${first.lap}, P${last.place} on lap ${last.lap}${d.finish && d.finish.place !== last.place ? `, finished P${d.finish.place}` : ""}.`;
  }
  function hoverPlaces(box, d, v) {
    const svg = box.querySelector(".db-pl"), read = box.querySelector(".db-pl-read"), s = placeScale(d, v);
    if (!svg || !s) return;
    const at = svg.querySelector(".db-vs-at"), rest = read.textContent;
    svg.addEventListener("pointermove", e => {
      const r = svg.getBoundingClientRect(), x = (e.clientX - r.left) / r.width * PL.w;
      const near = list => list.reduce((a, b) => Math.abs(s.x(b.atS) - x) < Math.abs(s.x(a.atS) - x) ? b : a), p = near(s.mine);
      const then = s.theirs.filter(t => t.atS <= p.atS).pop(); // their place as they last crossed the line
      at.setAttribute("x1", s.x(p.atS)); at.setAttribute("x2", s.x(p.atS)); at.removeAttribute("hidden");
      read.textContent = `Lap ${p.lap}: you ${p.place ? `P${p.place}` : "were towed, no place"}${then ? `, ${shortName(v.rival.name)} P${then.place}${then.lap !== p.lap ? ` on lap ${then.lap}` : ""}` : ""}.`;
    });
    svg.addEventListener("pointerleave", () => { at.setAttribute("hidden", ""); read.textContent = rest; });
  }

  // Lap time, fuel and tread through the session (12-28, his: "a chart for lap times vs fuel vs tread percent", in a pop-out):
  // three charts on one lap axis, each its own scale (never two scales on one chart). Lap times are the pace laps; fuel the tank
  // at the line; tread the most worn tyre, straight between iRacing's readings, as in the Laps table.
  const TR = { w: 960, l: 56, r: 14, t: 34, h: 140, gap: 50, foot: 30 };
  const TR_MAX_TICKS = 6;
  function trioScale(d) {
    const tyresOf = new Map((d.tyres ?? []).map(t => [t.lap, t]));
    const laps = d.laps.map(l => ({ l, timeS: notPace(l) ? null : l.timeS, fuelL: l.fuelL, tread: tyresOf.get(l.lap)?.treadPct ?? null, set: tyresOf.get(l.lap) }));
    const pace = laps.map(p => p.timeS).filter(t => t != null).sort((a, b) => a - b);
    if (laps.length < 2 || pace.length < 3) return null;
    const first = laps[0].l.lap, last = laps[laps.length - 1].l.lap, fuels = laps.map(p => p.fuelL).filter(f => f != null);
    const treads = laps.map(p => p.tread).filter(t => t != null), lowest = treads.length ? Math.min(...treads) : 90;
    const panels = [
      { key: "timeS", title: "Lap time, lower is quicker (pace laps only)", ...paceRange(pace), label: t => t >= 60 ? `${Math.floor(t / 60)}:${(t % 60).toFixed(1).padStart(4, "0")}` : t.toFixed(1) },
      { key: "fuelL", title: "Fuel in the tank at the line, L", low: 0, high: Math.max(d.tankL ?? 0, ...fuels, 1), label: f => f.toFixed(0), none: !fuels.length && "no fuel readings" },
      { key: "tread", title: "Tread left on the most worn tyre, %", low: Math.max(0, Math.floor((lowest - 2) / 5) * 5), high: 100, label: t => t.toFixed(0), none: !treads.length && "no tread readings" },
    ].map((p, i) => ({ ...p, top: TR.t + i * (TR.h + TR.gap) }));
    return { laps, panels, first, last, bottom: panels[2].top + TR.h,
      x: lap => TR.l + (lap - first) / Math.max(1, last - first) * (TR.w - TR.l - TR.r),
      y: (p, v) => p.top + (1 - (Math.min(Math.max(v, p.low), p.high) - p.low) / Math.max(1e-9, p.high - p.low)) * TR.h };
  }
  // Up to TR_MAX_TICKS round values from low to high.
  function trioTicks(low, high) {
    const step = [0.1, 0.2, 0.5, 1, 2, 5, 10, 20, 25, 50].find(k => (high - low) / k <= TR_MAX_TICKS - 1) ?? 100, ticks = [];
    for (let k = Math.ceil(low / step); k * step <= high + 1e-9 && ticks.length < TR_MAX_TICKS; k++) ticks.push(k * step);
    return ticks;
  }
  function trioPanel(s, p) {
    const grid = trioTicks(p.low, p.high).map(v => { const y = s.y(p, v).toFixed(1); return `<line class="db-vs-grid" x1="${TR.l}" x2="${TR.w - TR.r}" y1="${y}" y2="${y}"/><text x="${TR.l - 6}" y="${(+y + 4).toFixed(1)}" text-anchor="end">${p.label(v)}</text>`; }).join("");
    let path = "", up = false;
    for (const q of s.laps) {
      const v = q[p.key];
      if (v == null) { up = false; continue; }
      path += `${up ? "L" : "M"}${s.x(q.l.lap).toFixed(1)} ${s.y(p, v).toFixed(1)}`; up = true;
    }
    const pace = p.key === "timeS" ? s.laps.filter(q => q.timeS != null) : [];
    const dots = pace.map(q => q.timeS > p.high ? `<path class="me" d="M${s.x(q.l.lap).toFixed(1)} ${p.top - 5}l4.5 8h-9z"/>`
      : pace.length <= 80 ? `<circle class="me" cx="${s.x(q.l.lap).toFixed(1)}" cy="${s.y(p, q.timeS).toFixed(1)}" r="2.6"/>` : "").join("");
    const none = p.none ? `<text x="${(TR.l + TR.w) / 2}" y="${p.top + TR.h / 2}" text-anchor="middle">${p.none}</text>` : "";
    return `<text class="db-trio-h" x="${TR.l}" y="${p.top - 16}">${p.title}</text>${grid}<path class="db-vs-line me" d="${path}"/>${dots}${none}`;
  }
  function trioChart(d) {
    const s = trioScale(d);
    if (!s) return `<p class="note">Not enough laps at pace for the chart.</p>`;
    const band = (q, cls) => `<rect class="${cls}" x="${(s.x(q.l.lap - 0.5)).toFixed(1)}" y="${TR.t}" width="${(s.x(q.l.lap + 0.5) - s.x(q.l.lap - 0.5)).toFixed(1)}" height="${s.bottom - TR.t}"/>`;
    const slow = s.laps.filter(q => q.l.caution).map(q => band(q, "db-vs-caution")).join("");
    const pits = s.laps.filter(q => q.l.pitRoad).map(q => `<line class="db-trio-pit" x1="${s.x(q.l.lap).toFixed(1)}" x2="${s.x(q.l.lap).toFixed(1)}" y1="${TR.t}" y2="${s.bottom}"/>`).join("");
    const fresh = s.laps.filter((q, i) => i > 0 && q.set?.newTyres).map(q => `<text x="${s.x(q.l.lap).toFixed(1)}" y="${s.panels[2].top + TR.h - 6}" text-anchor="middle">${q.set.newTyres === 4 ? "new set" : `${q.set.newTyres} new`}</text>`).join("");
    const every = Math.max(1, Math.ceil(s.laps.length / 16)), foot = s.bottom + 20;
    const ticks = s.laps.filter((q, i) => i % every === 0).map(q => `<text x="${s.x(q.l.lap).toFixed(1)}" y="${foot}" text-anchor="middle">${q.l.lap}</text>`).join("");
    const marks = [pits && ['<line x1="7" x2="7" y1="0" y2="14" class="db-trio-pit"/>', "pit lap"], slow && ['<rect class="db-vs-caution" width="14" height="14"/>', "caution"]].filter(Boolean);
    return `<div class="db-vs-key">${marks.map(([shape, name]) => `<span class="mark"><svg viewBox="0 0 14 14" aria-hidden="true">${shape}</svg>${name}</span>`).join("")}</div>`
      + `<svg class="db-vs db-trio-svg" viewBox="0 0 ${TR.w} ${foot + 8}" role="img" aria-label="Lap time, fuel and tread by lap; the numbers are in the Laps table">${slow}${pits}`
      + s.panels.map(p => trioPanel(s, p)).join("") + fresh + ticks + `<text x="${TR.l - 6}" y="${foot}" text-anchor="end">Lap</text>`
      + `<line class="db-vs-at" y1="${TR.t}" y2="${s.bottom}" hidden/></svg><p class="db-vs-read db-trio-read" aria-live="off">Point at a lap for its time, fuel and tread.</p>`;
  }
  // Pointing finds the nearest lap: one line through all three charts, its numbers under them.
  function hoverTrio(box, d) {
    const svg = box.querySelector(".db-trio-svg"), read = box.querySelector(".db-trio-read"), s = trioScale(d);
    if (!svg || !s) return;
    const at = svg.querySelector(".db-vs-at"), rest = read.textContent;
    svg.addEventListener("pointermove", e => {
      const r = svg.getBoundingClientRect(), x = (e.clientX - r.left) / r.width * TR.w;
      const q = s.laps.reduce((a, b) => Math.abs(s.x(b.l.lap) - x) < Math.abs(s.x(a.l.lap) - x) ? b : a), why = notPace(q.l);
      at.setAttribute("x1", s.x(q.l.lap)); at.setAttribute("x2", s.x(q.l.lap)); at.removeAttribute("hidden");
      const time = why === "pit" ? "pit" : `${lapTime(q.l.timeS)}${why ? ` (${why})` : ""}`;
      const tread = q.tread == null ? "tread –" : `tread ${Math.round(q.tread)} %, ${q.set.lapsOnSet} ${q.set.lapsOnSet === 1 ? "lap" : "laps"} on the set`;
      read.textContent = `Lap ${q.l.lap}: ${time} · ${q.fuelL == null ? "fuel –" : `${n(q.fuelL)} L`} · ${tread}.`;
    });
    svg.addEventListener("pointerleave", () => { at.setAttribute("hidden", ""); read.textContent = rest; });
  }
  // The chart opens over the page, wide (his: "as pop out window or expandable window"); drawn when it opens.
  function trioButton(box, d) {
    const open = box.querySelector(".db-trio-open"), dlg = box.querySelector(".db-trio");
    if (!open || !dlg) return;
    open.addEventListener("click", () => {
      dlg.innerHTML = `<div class="db-trio-top"><h3>Lap time, fuel and tread</h3><form method="dialog"><button class="db-trio-close">Close</button></form></div>${trioChart(d)}`;
      dlg.showModal();
      hoverTrio(dlg, d);
    });
    dlg.addEventListener("click", e => { if (e.target === dlg) dlg.close(); }); // a click outside the chart
  }

  // The medians by his stints, or by thirds without a stop (12-25, his): the answer in words as well as a sign.
  function versusParts(v, who) {
    const split = v.split, few = p => `${p.mineS == null ? "you" : who} had ${p.mineS == null ? p.mineLaps : p.theirLaps} at pace; a median takes 3`;
    const gap = p => p.gapS == null ? `<span class="db-why" title="${esc(few(p))}">too few laps</span>` : Math.abs(p.gapS) < 0.005 ? "even" : `${Math.abs(p.gapS).toFixed(2)} ${p.gapS > 0 ? "slower" : "quicker"}`;
    const range = p => p.fromLap === p.toLap ? p.fromLap : `${p.fromLap}–${p.toLap}`;
    const stopped = p => p.theirStops.length ? ` <small title="${esc(`${who} stopped in here: these laps are on both sides of the stop`)}">stop L${p.theirStops.join(", L")}</small>` : "";
    const rows = split.parts.map(p => `<tr><td>${range(p)}</td><td title="median of ${p.mineLaps} laps">${lapTime(p.mineS)}</td><td title="median of ${p.theirLaps} laps">${lapTime(p.theirsS)}${stopped(p)}</td><td>${gap(p)}</td></tr>`).join("");
    const known = split.parts.filter(p => p.gapS != null), first = known[0], last = known[known.length - 1];
    const drift = (a, b) => Math.abs(b - a) < 0.005 ? "held" : `${b > a ? "lost" : "found"} ${Math.abs(b - a).toFixed(2)}`;
    const said = known.length < 2 ? "" : `<p class="db-vs-sum">First ${split.byStop ? "stint" : "third"} to last: you ${drift(first.mineS, last.mineS)} s a lap, ${esc(who)} ${drift(first.theirsS, last.theirsS)}.</p>`;
    return `<table class="db-t db-vs-t"><thead><tr>${split.byStop ? `<th title="your laps between two stops in your box">Stint</th>` : `<th title="you made no stop: your laps in thirds">Laps</th>`}<th title="the median lap: green, off pit road, not a run's first">You</th><th>${esc(who)}</th><th>You were, s a lap</th></tr></thead><tbody>${rows}</tbody></table>${split.leftOut ? `<p class="db-vs-sum">Your ${split.parts.length} longest stints; ${split.leftOut} shorter ${split.leftOut === 1 ? "one" : "ones"} left out.</p>` : ""}${said}`;
  }

  // Pointing (or touching) finds his nearest lap: its line on the chart, and both times under it.
  function hoverVersus(box, v) {
    const svg = box.querySelector(".db-vs"), read = box.querySelector(".db-vs-read"), s = versusScale(v);
    if (!svg || !s) return;
    const at = svg.querySelector(".db-vs-at"), rest = read.textContent, who = shortName(v.rival.name), kinds = new Map(v.mine.map(l => [l.lap, l]));
    svg.addEventListener("pointermove", e => {
      if (e.target.dataset?.said) { at.setAttribute("hidden", ""); read.textContent = e.target.dataset.said; return; }
      const r = svg.getBoundingClientRect(), x = (e.clientX - r.left) / r.width * VS.w;
      const l = v.mine.reduce((a, b) => Math.abs(s.x(b.atS) - x) < Math.abs(s.x(a.atS) - x) ? b : a), row = v.rows.find(q => q.lap === l.lap), t = row?.theirs;
      at.setAttribute("x1", s.x(l.atS)); at.setAttribute("x2", s.x(l.atS)); at.removeAttribute("hidden");
      const said = q => `${lapTime(q.timeS)}${notPace(q) ? ` (${notPace(q)})` : ""}`;
      read.textContent = `Lap ${l.lap}: you ${said(kinds.get(l.lap))}${t ? `, ${who} ${said(t)}${t.lap !== l.lap ? ` on lap ${t.lap}` : ""}` : ""}${row?.gapS != null ? `, you ${signed(row.gapS)}` : ""}.`;
    });
    svg.addEventListener("pointerleave", () => { at.setAttribute("hidden", ""); read.textContent = rest; });
  }

  const lapWeather = l => l ? `<td>${whole(l.trackC)}</td><td title="${esc(`${from(l.wind)}, ${whole(l.wind.lowKmh)} to ${whole(l.wind.highKmh)}`)}">${windText(l.wind)}</td>` : "<td>–</td><td>–</td>";

  // Sections (12-19, his): his time through each, lap by lap, under each run's windows: the run's median lap and each
  // section's median, plus the slow margin. A time over its window is marked (a mistake, not pace).
  function sectionsTable(d, w) {
    if (!d.sections?.length || !d.sectionLaps?.length) return "";
    const lapOf = new Map(d.laps.map(l => [l.lap, l])), secs = v => v == null ? "—" : v.toFixed(2);
    const head = `<tr><th>Lap</th>${d.sections.map(s => `<th title="${esc(`${Math.round(s.fromPct * (d.trackLengthM || 0))} to ${Math.round(s.toPct * (d.trackLengthM || 0))} m`)}">${esc(s.name)}</th>`).join("")}<th>Lap</th></tr>`;
    const wind = w ? `<tr class="win"><td title="the wind as your car met it, on average over the session, km/h">Wind</td>${d.sections.map((s, k) => `<td>${sectionWind(w.sections[k])}</td>`).join("")}<td></td></tr>` : "";
    const body = wind + d.sectionRuns.map(r => {
      const win = `<tr class="win"><td>${r.firstLap}–${r.lastLap}</td>${r.limitsS.map(v => `<td>≤ ${secs(v)}</td>`).join("")}<td>≤ ${r.lapLimitS ? lapTime(r.lapLimitS) : "—"}</td></tr>`;
      const rows = d.sectionLaps.filter(l => l.lap >= r.firstLap && l.lap <= r.lastLap).map(l => {
        const lap = lapOf.get(l.lap), t = lap?.timeS;
        return `<tr><td>${l.lap}</td>${l.timesS.map((v, k) => `<td class="${v != null && r.limitsS[k] != null && v > r.limitsS[k] ? "over" : ""}">${secs(v)}</td>`).join("")}`
          + `<td class="${t > 0 && r.lapLimitS && t > r.lapLimitS ? "over" : ""}">${t > 0 ? lapTime(t) : "—"}</td></tr>`;
      }).join("");
      return win + rows;
    }).join("");
    return `<section class="grp db-sections"><h3>Sections <span class="bf-hint">${d.sectionsMine ? "yours" : `<span title="cut where your long flat-out runs end, never at the line">Soma's picks</span>`}, edited on the Track tab</span></h3>`
      + `<div class="db-scroll"><table class="db-t"><thead>${head}</thead><tbody>${body}</tbody></table></div><p class="note">≤ is the run's median + ${d.slowPercent} %; a time over it is amber.${w ? " Wind in km/h: head is against you, tail behind you, side across you from either side; averaged over the section." : ""}</p></section>`;
  }

  // Where the fuel weight's cost came from (12-22): his fuel plans here, or the panel's placeholder.
  const fuelCostFrom = d => d.fuelCostMeasured ? "measured from your fuel plans here" : "placeholder, on the panel";

  function runsTable(d, w) {
    if (!d.runs.length) return "";
    const rows = d.runs.map((r, k) => `<tr><td>${r.firstLap}–${r.lastLap}</td><td>${r.usedLaps}</td><td>${r.raceLaps}</td><td>${lapTime(r.medianS)}</td><td>${n(r.fuelPerLapL, 2)}</td><td>${signed(r.tyreCostS, 3)}</td><td>${w?.runTrackC[k] == null ? "–" : whole(w.runTrackC[k])}</td></tr>`).join("");
    return `<section class="grp"><h3>Runs</h3><table class="db-t"><thead><tr><th>Laps</th><th>Used</th><th>Race laps</th><th>Median</th><th>L a lap</th><th title="Seconds a lap the tyres cost, fuel weight taken out at ${n(d.fuelCostSPerKg, 3)} s per kg (${fuelCostFrom(d)})">Tyres s/lap</th><th class="db-wrap" title="the track's temperature, on average over the run">Track °C</th></tr></thead><tbody>${rows}</tbody></table>`
      + `<p class="note">Used: timed, green, not the run's first lap, within ${d.slowPercent} % of the run's median; track limits stay in. Race laps: used, no incident. Tyres: fuel weight out at ${n(d.fuelCostSPerKg, 3)} s a lap per kg (${fuelCostFrom(d)}).</p></section>`;
  }

  // The tread at the session's last reading (12-23, his): a last row when it isn't the last stop's. In a race, the set as it
  // finished; iRacing updates it in the box and when the car leaves the track.
  function treadEndRow(d, pct, repairs) {
    const end = d.treadEnd;
    const last = d.stops.length ? d.stops[d.stops.length - 1].treadLeft : null;
    if (!end || (last && end.every((v, i) => pct(v) === pct(last[i])))) return "";
    return `<tr><td title="tread at the session's last reading: after the flag in a race">End</td><td></td><td></td><td></td><td></td>${end.map(v => `<td>${pct(v)}</td>`).join("")}${"<td></td>".repeat(repairs)}</tr>`;
  }

  function stopsTable(d) {
    const pct = v => v == null ? "–" : Math.round(v);
    // The repair columns only when a stop had any, and a black flag on a line of its own: the table fits its column (12-25).
    const needed = d.stops.some(s => s.repairS > 0), offered = d.stops.some(s => s.optRepairS > 0), end = treadEndRow(d, pct, needed + offered);
    if (!d.stops.length && !end) return "";
    const rows = d.stops.map(s => `${s.blackFlag ? `<tr class="win"><td colspan="${9 + needed + offered}">Black flag, ${s.stoppedS > 0 ? "stopped" : "drive-through"}</td></tr>` : ""}<tr><td>${s.lap}</td><td>${n(s.laneS)}</td><td>${n(s.stoppedS)}</td><td>${n(s.fuelAddedL)}</td><td>${s.tyresChanged}</td>${s.treadLeft.map(v => `<td>${pct(v)}</td>`).join("")}${needed ? `<td>${s.repairS > 0 ? n(s.repairS) : ""}</td>` : ""}${offered ? `<td>${s.optRepairS > 0 ? (s.optRepairDoneS != null ? `${n(s.optRepairDoneS)} of ${n(s.optRepairS)}` : n(s.optRepairS)) : ""}</td>` : ""}</tr>`).join("") + end;
    return `<section class="grp"><h3>Stops</h3><div class="db-scroll"><table class="db-t db-stops-t"><thead><tr><th>Lap</th><th title="seconds on pit road">Lane s</th><th title="seconds stopped in the box">Stop s</th><th>Fuel L</th><th>Tyres</th><th title="tread left, %">LF %</th><th>RF %</th><th>LR %</th><th>RR %</th>${needed ? `<th title="required repairs">Repair s</th>` : ""}${offered ? `<th title="optional repairs done of those on offer (iRacing keeps what's done for the next stop)">Optional s</th>` : ""}</tr></thead><tbody>${rows}</tbody></table></div></section>`;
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
    return `<div class="db-scroll"><table class="db-t db-names"><thead><tr><th>#</th><th>Driver</th><th title="the median of their green laps">Typical</th>`
      + `<th title="to the quickest typical">Gap</th><th>Best</th><th title="green laps counted">Laps</th></tr></thead><tbody>${rows}</tbody></table></div>`;
  }

  // The track (12-18, his): Soma's traced outline, the line marked, every incident a red dot where it happened.
  function trackMap(v, weather) {
    const { d, map } = v;
    if (!map || !map.points || map.points.length < 10) return `<h3>Track</h3><p class="note">No map of this track yet: Soma traces one from a clean lap.</p>`;
    const pts = map.points, xs = pts.map(p => p[0]), ys = pts.map(p => p[1]);
    const x0 = Math.min(...xs), y0 = Math.min(...ys), w = Math.max(...xs) - x0 || 1, h = Math.max(...ys) - y0 || 1, pad = Math.max(w, h) * 0.06;
    const at = pct => pts[Math.min(pts.length - 1, Math.max(0, Math.round(((pct % 1) + 1) % 1 * pts.length)))];
    const path = pts.map((p, i) => `${i ? "L" : "M"}${p[0].toFixed(1)} ${p[1].toFixed(1)}`).join("") + "Z";
    const r = Math.max(w, h) / 90, s0 = pts[0];
    const dots = d.incidents.map(i => { const p = at(i.lapPct); return `<circle cx="${p[0].toFixed(1)}" cy="${p[1].toFixed(1)}" r="${(r * (1 + 0.4 * (i.added - 1))).toFixed(1)}"><title>lap ${i.lap}, +${i.added}</title></circle>`; }).join("");
    const labels = v.turns.map((t, k) => { const p = at(t); return `<g class="db-turn" data-turn="${k}"><circle cx="${p[0].toFixed(1)}" cy="${p[1].toFixed(1)}" r="${(r * 2.2).toFixed(1)}"/><text x="${p[0].toFixed(1)}" y="${p[1].toFixed(1)}" font-size="${(r * 2.4).toFixed(1)}">${k + 1}</text></g>`; }).join("");
    // The wind's mark (12-25, his: "wind on the track map") goes in the corner furthest from the track; the picture grows
    // upwards or downwards when even that one is tight.
    const wind = weather?.wind, windSays = wind ? `${whole(wind.kmh)} km/h ${from(wind)}` : "", R = Math.max(w, h) * 0.05;
    const box = [x0 - pad, y0 - pad, w + 2 * pad, h + 2 * pad];
    const room = c => Math.min(...pts.map(p => Math.hypot(p[0] - c[0], p[1] - c[1])));
    const mark = [[x0 + R, y0 + R], [x0 + w - R, y0 + R], [x0 + R, y0 + h - R], [x0 + w - R, y0 + h - R]].reduce((a, c) => room(c) > room(a) ? c : a);
    const short = wind ? Math.max(0, R * 2 - room(mark)) : 0;
    if (short > 0) { const up = mark[1] < y0 + h / 2; mark[1] += up ? -short : short; box[3] += short; if (up) box[1] -= short; }
    return `<h3>Track</h3><p class="note">${v.turns.length} turns, ${v.mine ? "yours" : "Soma's picks"} (edit them on the Track tab).</p><svg class="db-map" id="db-map" viewBox="${box.map(b => b.toFixed(1)).join(" ")}" role="img" aria-label="Track map, north up, with ${d.incidents.length} incidents${wind ? `; wind ${esc(windSays)}` : ""}">`
      + `<path d="${path}" class="db-road" style="stroke-width:${(r * 1.2).toFixed(1)}"/><rect x="${(s0[0] - r).toFixed(1)}" y="${(s0[1] - r).toFixed(1)}" width="${(2 * r).toFixed(1)}" height="${(2 * r).toFixed(1)}" class="db-sf"><title>Start/finish</title></rect><g>${labels}</g><g class="db-incs">${dots}</g>${wind ? windMark(wind, windSays, mark, R) : ""}</svg>`;
  }

  // A ring with north marked, the arrow blowing across it, the speed under it; no arrow when it came from all over.
  function windMark(wind, says, [x, y], R) {
    const blows = wind.shifting || whole(wind.kmh) === 0 ? "" : `<path transform="rotate(${(wind.fromDeg + 180).toFixed(1)})" d="M0 ${-R * 0.75}L${R * 0.34} ${-R * 0.1}H${R * 0.12}V${R * 0.7}H${-R * 0.12}V${-R * 0.1}H${-R * 0.34}Z"/>`;
    return `<g class="db-wind" transform="translate(${x.toFixed(1)} ${y.toFixed(1)})"><title>Wind ${esc(says)}</title><circle r="${R.toFixed(1)}"/>${blows}`
      + `<text y="${(-R * 1.2).toFixed(1)}" font-size="${(R * 0.6).toFixed(1)}">N</text><text y="${(R * 1.7).toFixed(1)}" font-size="${(R * 0.6).toFixed(1)}">${whole(wind.kmh)} km/h</text></g>`;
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

  // Who was out before the end, and why (12-25, his). iRacing gives only disconnected, disqualified or running.
  const OUT = { stopped: ["stopped", "iRacing still says running, but it didn't cross the line in the last lap and a quarter before the flag"], disconnected: ["disconnected", ""], disqualified: ["disqualified", ""], neverStarted: ["never started", ""] };
  function outTable(d) {
    const out = d.race?.out ?? [];
    if (!out.length) return "";
    return `<section class="grp"><h3>Out of the race</h3><table class="db-t db-names db-out"><thead><tr><th>Place</th><th>Driver</th><th title="laps done">Laps</th><th>Why</th></tr></thead><tbody>`
      + out.map(o => `<tr><td>${o.place ? `P${o.place}` : "–"}</td><td>${esc(o.name)}</td><td>${o.laps}</td><td title="${esc(OUT[o.why][1])}">${OUT[o.why][0]}</td></tr>`).join("") + `</tbody></table></section>`;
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
