// Race briefing tab (Chris, 12-11): what races.db knows for a track and car, the race plan from his rules, and what
// to get in practice. The numbers are worked out by Soma (BriefingSource); this only asks and draws.
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  // combos: the tracks and cars in races.db; pick: the one shown (an index into combos).
  // session: "trackId:carId" of the session iRacing has loaded ("" for none); follow: the pick tracks it (his ask,
  // 12-11: automatic on joining) until he picks another by hand; watching: a session check is under way. best: the field's best lap in the loaded session last seen (01-01).
  let combos = [], pick = -1, loaded = false, asked = 0, typing = 0;
  // qrun: the qualifying laps he'll run (his up/down, 12-14), null = all possible; qpos: the laps possible last shown.
  let qrun = null, qpos = 0;
  let session = "", follow = true, watching = false, reads = 0, best = null;
  // grid: the loaded event's (StartingGrid), null without a race in it; gridFor: its track and car; gridDrawn: what's on screen, as text.
  // weather: the loaded session's now; brief: the briefing drawn; tilesDrawn: the tiles on screen, as text.
  let grid = null, gridFor = "", gridDrawn = "", weather = null, brief = null, tilesDrawn = "";
  const takeGrid = status => { grid = status?.grid ?? null; gridFor = keyOf(status?.session); weather = status?.weather ?? null; };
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
    takeGrid(state?.status);
    reads = state?.status?.raceDbChanges ?? reads; // what this load already shows
    combos = await getJson("/api/briefing/options");
    const want = follow ? liveIndex() : combos.findIndex(c => keyOf(c) === kept);
    pick = combos.length ? Math.max(0, want) : -1;
    picker.set(items(), pick >= 0 ? keyOf(combos[pick]) : null);
    liveButton();
    loaded = true;
  }

  // "Current session" shows when a session is loaded and another track or car is shown.
  function liveButton() { $("bf-live").hidden = !session || keyOf(combos[pick]) === session; showGrid(); }

  // The grid (12-25, his: "the qualifying order and the starting position and all that once we know it ... iRating line,
  // current, iRating expected position"): the loaded event's, in his class, while its track and car are the ones shown.
  const GRID_TITLES = {
    set: "The grid", provisional: 'The grid so far <span class="bf-hint">qualifying is open</span>',
    byIRating: 'The field <span class="bf-hint">by iRating, no grid yet</span>',
  };
  const points = somaTiles.points;
  function showGrid() {
    const here = gridFor && keyOf(combos[pick]) === gridFor, shown = here ? grid : null;
    showTiles(shown, here ? weather : null);
    const text = JSON.stringify(shown);
    if (text === gridDrawn) return; // the page asks every 2 s: drawn only on a change
    gridDrawn = text;
    $("bf-grid").hidden = !shown;
    if (!shown) return;
    $("bf-grid-h").innerHTML = GRID_TITLES[shown.order];
    const cols = GRID_COLUMNS.filter(c => c.when(shown));
    $("bf-grid-rows").innerHTML = `<table class="db-t"><thead><tr>${cols.map(c => `<th scope="col"${c.title ? ` title="${c.title}"` : ""}>${c.head}</th>`).join("")}</tr></thead>`
      + `<tbody>${gridRows(shown, cols)}</tbody></table>`;
  }
  // The grid's columns (12-25, his: "the iRating ranking in there too ... up-down arrows compared to the grid ... their safety rating,
  // license"). By iRating, the # is the rank already. An arrow has its count and its words, so it reads without its colour.
  const ordered = g => g.order !== "byIRating";
  const GRID_COLUMNS = [
    { head: "#", when: () => true, cell: (r, g, i) => r.place ?? (ordered(g) ? "\u2013" : i + 1) },
    { head: "Driver", when: () => true, cell: r => {
      const note = r.me ? "you" : r.racedBefore ? `raced ${r.racedBefore}\u00d7` : "";
      return `${esc(r.name)}${note ? ` <small>${note}</small>` : ""}`;
    } },
    { head: "Licence", title: "Licence class and safety rating", when: g => g.rows.some(r => r.licence), cell: r => esc(r.licence ?? "\u2013") },
    { head: "iRating", when: () => true, cell: r => r.iRating || "\u2013" },
    { head: "Rank", title: "Place by iRating in your class. \u25b2 on the grid ahead of it, \u25bc behind it, by that many places",
      when: g => ordered(g) && g.expected != null, cell: r => r.rank == null ? "\u2013" : `${r.rank}${arrow(r.aheadOfRank)}` },
    { head: "Time", title: "Best qualifying lap", when: ordered, cell: r => r.qualiS ? lap(r.qualiS) : "no time" },
    { head: "Worth", title: "Your iRating change if you finish in this place, an estimate", when: () => true, cell: r => r.changeHere != null ? points(r.changeHere) : "" },
  ];
  function arrow(places) {
    if (!places) return `<span class="bf-move"></span>`; // the slot, so the ranks line up
    const n = Math.abs(places), up = places > 0, says = `${n} ${n === 1 ? "place" : "places"} ${up ? "ahead of" : "behind"} iRating rank`;
    return `<span class="bf-move ${up ? "up" : "down"}" title="${says}"><span aria-hidden="true">${up ? "\u25b2" : "\u25bc"}${n}</span><span class="vh">, ${says}</span></span>`;
  }
  // The tiles (12-25, his): the Debrief's, in the same places, saying what's expected. What races.db or iRacing doesn't have is left out;
  // the field, what his safety rating allows and the weather come with the loaded session.
  const { join, lap } = somaTiles;
  function expectedTiles(g) {
    if (g?.expected == null) return g?.myPlace ? [["Start", `P${g.myPlace}`, `of ${g.rows.length}`]] : []; // no ratings in this field
    const mine = g.rows.find(r => r.me), start = g.myPlace ? `${g.order === "set" ? "you start" : "you're"} P${g.myPlace}${g.overallPlace ? `, P${g.overallPlace} overall` : ""}` : "";
    return [["Expected", `P${g.expected}`, join([`by iRating, of ${g.rows.length}`, start])],
      ["iRating", g.myIRating, join([g.myPlace && mine?.changeHere != null ? `${points(mine.changeHere)} est. from P${g.myPlace}` : "", `field ${g.strengthOfField}`, somaTiles.line(g.iRatingLine, g.rows.length)])]];
  }
  function raceTile(b) {
    const h = b.head, stop = h.stopS ? `, ~${h.stopS.toFixed(0)} s${h.stops > 1 ? " each" : ""} + the fill` : "";
    const stops = h.stops == null ? "" : h.stops === 0 ? "no stop" : `${h.stops} ${h.stops === 1 ? "stop" : "stops"}${stop}`;
    return b.minutes != null ? ["Race", `${+b.minutes.toFixed(1)} min`, join([h.raceLaps ? `${h.raceLaps} laps` : "", stops])]
      : ["Race", h.raceLaps ?? "\u2013", h.raceLaps ? join(["laps", stops]) : "needs its length"];
  }
  function tiles(b, g, w) {
    const h = b.head, s = h.safety;
    const top = [
      ...expectedTiles(g), raceTile(b),
      ["Here before", h.racesHere || "\u2013", h.racesHere ? join([h.racesHere === 1 ? "race" : "races", h.bestFinishHere ? `best P${h.bestFinishHere}` : ""]) : "first race"],
      ["Typical", lap(b.typicalLapS), h.leadersLapS ? `leaders ${lap(h.leadersLapS)}` : b.typicalLapS ? "" : "no green laps yet"],
      ["Best", lap(h.bestLapS), h.bestLapS ? "yours here" : ""],
    ], rest = [
      ["Fuel a lap", b.litresPerLap ? `${b.litresPerLap.toFixed(2)} L` : "\u2013", join([b.tankL ? `tank ${b.tankL.toFixed(1)} L` : "", h.lapsATank ? `${Math.floor(h.lapsATank)} laps` : ""])],
      ...(s ? [["Incidents", s.allowed == null ? "\u2013" : `${s.allowed}x`, `${s.allowed == null ? "" : "allowed \u00b7 "}${s.text}, you want ${s.wanted.toFixed(2)}`]] : []),
      ...(w ? somaTiles.weather(w) : []),
    ];
    return somaTiles.rows(top, rest);
  }
  function showTiles(g, w) {
    const html = brief ? tiles(brief, g, w) : "";
    if (html !== tilesDrawn) $("bf-tiles").innerHTML = tilesDrawn = html; // the page asks every 2 s: drawn only on a change
  }
  // The line goes under the last place that gains; none when every place does, or none do.
  function gridRows(g, cols) {
    let gains = false;
    return g.rows.map((r, i) => {
      const under = gains && r.changeHere != null && r.changeHere <= 0;
      gains = r.changeHere > 0;
      return (under ? `<tr class="line"><td colspan="${cols.length}">iRating line: below here loses</td></tr>` : "")
        + `<tr${r.me ? ` class="best"` : ""}>${cols.map(c => `<td>${c.cell(r, g, i)}</td>`).join("")}</tr>`;
    }).join("");
  }

  // At every page poll while the tab is open (the page's soma:status, 12-19; every 5 s before): a new session (joined, or
  // another car) is picked and briefed on its own, and anything new in races.db (a practice read, the header's Refresh, a
  // finished recording) is drawn where he is.
  async function watch(status) {
    if (watching || !loaded || document.querySelector('section[data-page="briefing"]').hidden) return;
    watching = true;
    try {
      const now = keyOf(status?.session), read = status?.raceDbChanges ?? 0, bestNow = status?.fastestClassBestS ?? null;
      if (picker.busy) return; // he's picking: try again on the next check
      if (now !== session) {
        follow = true;
        await loadCombos();
        await draw(false);
      } else if (read !== reads) {
        await loadCombos(); // the counts, and any track or car new to races.db; his pick kept
        await draw(true); // his typed lengths kept
      } else if (bestNow !== best) {
        await draw(true); // a new best lap moved Soma's Fastest class lap (01-01)
      }
      reads = read;
      best = bestNow;
    } catch (e) {
      note(`Session not read: ${e.message}`);
    } finally {
      watching = false;
    }
  }

  // The picker (his ask, 12-11: typeable; 12-19: the page's one dropdown, picker.js). Items: track, then car and sessions.
  const picker = somaPicker($("bf-pick"), {
    label: "Track and car", placeholder: "Type a track or car: tsukuba, lights, langley...", none: "No track or car matches",
    choose: v => choose(combos.findIndex(c => keyOf(c) === v)),
  });
  const items = () => combos.map(c => ({
    value: keyOf(c), title: c.track, box: label(c),
    detail: `${c.car} · ${c.sessions} ${c.sessions === 1 ? "session" : "sessions"}${keyOf(c) === session ? " · loaded in iRacing" : ""}`,
  }));

  function choose(i) {
    if (!Number.isInteger(i) || i < 0 || i >= combos.length) return;
    const changed = i !== pick;
    pick = i;
    follow = keyOf(combos[i]) === session;
    liveButton();
    picker.set(items(), keyOf(combos[i])); // the Current session button chooses here too
    if (changed) { showPlans(); void draw(applyPlan(planFor(combos[i]))); } // a saved plan's inputs, else this track's; draw shows its own failures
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
  // How far a tank goes (12-19, his: "next to the tank input ... pure race laps"): the typed tank, else the plan's, at his
  // burn here, in laps or minutes as the race's length is set; no formation, no margin.
  let reach = {};
  function showReach() {
    const tank = tankL() || reach.tankL, laps = tank && reach.perLap > 0 ? tank / reach.perLap : null;
    $("bf-reach").textContent = !laps ? "" : $("bf-timed").checked && reach.lapS > 0
      ? `(${Math.floor(laps * reach.lapS / 60)} min)` : `(${laps.toFixed(1)} laps)`;
    // The car's full tank beside it (12-30, his: "the car's usual tank size ... as a percentage and as a full tank").
    $("bf-full").textContent = !(tank > 0 && reach.fullL > 0) ? ""
      : `· ${Math.round(tank / reach.fullL * 100)} % of ${+reach.fullL.toFixed(1)} L full`;
  }
  // Laps of fuel before the green as he types them (12-19, a full formation lap); null when blank or not a number.
  const greenLaps = () => { const t = $("bf-green").value.trim(), v = Number(t); return t !== "" && Number.isFinite(v) && v >= 0 && v <= 5 ? v : null; };
  const raceQuery = () => (lapS($("bf-lead").value) ? `&lead=${lapS($("bf-lead").value)}` : "") + (tankL() ? `&tank=${tankL()}` : "")
    + (greenLaps() !== null ? `&green=${greenLaps()}` : "");
  // The window's end as he types it: m:ss, or whole minutes; 0 when blank or not a time.
  function clockS(text) {
    const m = /^\s*(\d{1,3})(?::([0-5]\d))?\s*$/.exec(text || "");
    return m ? (Number(m[1]) * 60) + Number(m[2] || 0) : 0;
  }
  // Save race plan (12-14, his): the inputs, the strategy confirmed and the qualifying leave-by time for this track
  // and car, in one go. plans: the saved ones (Soma's settings); dirty: inputs changed since this one was saved.
  // Several plans per track and car (12-19, his: "this is why we need a race plan picker"), one per race length. His
  // pick is the one saved or picked last; on the grid Soma uses the plan of the race's length, else plans from the fuel
  // in the car and says so (12-20).
  let plans = [], dirty = false;
  const touched = p => Math.max(Date.parse(p.savedUtc), p.pickedUtc ? Date.parse(p.pickedUtc) : 0);
  const plansFor = c => c ? plans.filter(p => p.trackId === c.trackId && p.carId === c.carId).sort((a, b) => touched(b) - touched(a)) : [];
  const planFor = c => plansFor(c)[0];
  async function loadPlans() {
    const r = await fetch("/api/state", { cache: "no-store", signal: AbortSignal.timeout(10000) });
    if (!r.ok) throw new Error(`HTTP ${r.status}`);
    plans = (await r.json()).settings?.racePlans ?? [];
    showPlans();
  }
  const lengthText = p => p.laps != null ? `${p.laps} laps` : p.minutes != null ? `${+p.minutes.toFixed(1)} min` : "No race length";
  const planPicker = somaPicker($("bf-plans"), {
    label: "Saved race plans", placeholder: "No plan saved", none: "No plan saved for this track and car",
    choose: v => void pickPlan(v), // pickPlan shows its own failures in the note
  });
  function showPlans() {
    const here = plansFor(combos[pick]);
    planPicker.set(here.map(p => ({
      value: p.savedUtc, title: lengthText(p), box: `${lengthText(p)} · ${NAMES[p.strategy] ?? p.strategy}`,
      detail: `${NAMES[p.strategy] ?? p.strategy} · saved ${new Date(p.savedUtc).toLocaleString([], { weekday: "short", month: "short", day: "numeric", hour: "2-digit", minute: "2-digit" })}`,
    })), here[0]?.savedUtc ?? null);
    $("bf-del").disabled = !here.length;
  }
  async function changePlan(what, savedUtc) {
    const c = combos[pick];
    if (!c || !savedUtc) return;
    const r = await fetch(`/api/raceplan/${what}`, {
      method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ trackId: c.trackId, carId: c.carId, savedUtc }),
      signal: AbortSignal.timeout(10000) });
    if (!r.ok) throw new Error(`HTTP ${r.status}`);
    await loadPlans();
  }
  async function pickPlan(savedUtc) {
    try {
      await changePlan("pick", savedUtc);
      await draw(applyPlan(planFor(combos[pick])));
    } catch (e) { note(`Race plan not picked: ${e.message}`); }
  }
  async function deletePlan() {
    const p = planFor(combos[pick]);
    if (!p || !confirm(`Delete the ${lengthText(p)} plan (${NAMES[p.strategy] ?? p.strategy})?`)) return;
    try {
      await changePlan("delete", p.savedUtc);
      await draw(applyPlan(planFor(combos[pick])));
    } catch (e) { note(`Race plan not deleted: ${e.message}`); }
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
    $("bf-green").value = p?.beforeGreenLaps ?? "";
    $("bf-wet").checked = !!p?.wet; $("bf-dry").checked = !p?.wet;
    pitsPicked = p?.pitRule ? (p.pitRule === "together" ? "together" : "fuel") : null;
    qrun = p?.qualiRun ?? null;
    dirty = false;
    return !!p;
  }
  async function savePlan() {
    const c = combos[pick];
    if (!c) return;
    try {
      const r = await fetch(`/api/raceplan${askQuery(c, true)}`, {
        method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ strategy: chosen.strategy, confirmed: true, costed: chosen.costed }),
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
  // Pit rules (12-23): his pick, or the saved plan's; null follows the session (the switch shows what the briefing used).
  let pitsPicked = null;
  const pitsQuery = () => pitsPicked ? `&pits=${pitsPicked}` : "";
  const showPits = rule => { $("bf-together").checked = rule === "together"; $("bf-seq").checked = rule !== "together"; };

  // The briefing asked with what's in the boxes; saving a plan and Race this ask the same, so they keep what's shown (A1, 12-30).
  const askQuery = (c, useTyped) => `?track=${c.trackId}&car=${c.carId}${$("bf-wet").checked ? "&wet=1" : ""}${useTyped ? lengthQuery() : ""}${qualiQuery()}${raceQuery()}${pitsQuery()}`;

  // A newer request wins: an answer for an older pick is dropped.
  async function draw(useTyped) {
    const c = combos[pick];
    if (!c) { note("No tracks in races.db yet: record a session first."); return; }
    const ask = ++asked;
    try {
      const b = await getJson(`/api/briefing${askQuery(c, useTyped)}`);
      if (ask !== asked) return;
      note("");
      showPits(b.pitRule);
      $("bf-ready").textContent = b.ready;
      if (!useTyped) showLength(b);
      showRun(b);
      $("bf-tank").placeholder = b.tankL ? String(+b.tankL.toFixed(1)) : "";
      // Soma's from the session until he types one; beside it the real best and the percent on it (01-01, his).
      const sl = b.sessionLeader;
      $("bf-lead").placeholder = sl ? lapText(sl.lapS) : "n/a";
      $("bf-leadsrc").textContent = sl ? `· ${sl.className || "fastest class"} best ${lapText(sl.bestS)} in ${sl.session.toLowerCase()} + ${+sl.racePercent.toFixed(1)} %` : "";
      reach = { tankL: b.tankL, perLap: b.litresPerLap, lapS: b.typicalLapS, fullL: b.fullTankL };
      showReach();
      $("bf-green").placeholder = Number.isFinite(b.beforeGreenLaps) ? String(+b.beforeGreenLaps.toFixed(2)) : "";
      brief = b;
      showGrid();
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
  const NAMES = { fullTanks: "Full tanks", aggressive: "Even stints", aggressiveTwo: "Full, then even", fullThenEvenSpare: "Full, then even with spare", oneStopFewer: "Save a stop" };
  const COLOURS = { fullTanks: "var(--s1)", aggressive: "var(--s2)", aggressiveTwo: "var(--s4)", fullThenEvenSpare: "var(--s5)", oneStopFewer: "var(--s3)" };
  const lapText = (s, places = 2) => `${Math.floor(s / 60)}:${(s % 60).toFixed(places).padStart(places + 3, "0")}`;
  // chosen: the strategy saved for this track and car, and whether it's confirmed; the rows' Race this buttons read it.
  let trace = null, hover = -1, chosen = { strategy: "fullThenEvenSpare", confirmed: false, costed: false };
  // Each strategy row picks (12-14, his: the picker beside the charts, doubling as confirmed): Race this = pick and
  // confirm; the confirmed one's button takes the confirmation back; picked but not confirmed asks to confirm.
  // A costed row is its own pick (12-29, his: "so that when i click race this it's not confusing to soma which strat we're using").
  const isChosen = (s, costed) => s === chosen.strategy && !!costed === chosen.costed;
  function raceButton(s, costed) {
    const mine = isChosen(s, costed), on = mine && chosen.confirmed;
    const text = on ? "Racing this ✓" : mine ? "Confirm" : "Race this";
    return `<button type="button" class="sg-race${on ? " on" : mine ? " warn" : ""}" data-race="${s}" data-costed="${costed ? 1 : 0}" aria-pressed="${on}">${text}</button>`;
  }
  // A costed row's fuel weight and tyre wear against the baseline, half the tank and mid-stint (12-29, his).
  const signed = v => `${v < 0 ? "−" : "+"}${Math.abs(v).toFixed(0)} s`;
  const priced = l => l.costed ? ` · fuel weight ${signed(l.fuelS)} · tyre wear ${signed(l.wearS)}` : "";
  // Litres as the strategies show them: one decimal; short (below zero) says so.
  const litres = v => !Number.isFinite(v) ? "?" : v < 0 ? `${(-v).toFixed(1)} L short` : `${v.toFixed(1)} L`;
  // "best" boxed (12-27, his: "highlight it in some way"); Save a stop says its time only if the saving holds.
  const standing = (strategy, d) => strategy === "oneStopFewer"
    ? `${d < -0.5 ? `${(-d).toFixed(0)} s quicker` : d > 0.5 ? `+${d.toFixed(0)} s` : "even"} if you can save that much (untested)`
    : d < 0.5 ? '<strong class="sg-best">best</strong>' : `+${d.toFixed(0)} s`;
  function strategies(b) {
    const lines = b.strategies ?? [];
    chosen = { strategy: b.strategy || "fullThenEvenSpare", confirmed: !!b.confirmed, costed: !!b.strategyCosted };
    const appearing = $("bf-sg").hidden && lines.length > 0 && !!b.typicalLapS;
    $("bf-sg").hidden = !lines.length || !b.typicalLapS;
    if (appearing) chartsEnter();
    $("bf-sg-pick").hidden = !$("bf-sg").hidden;
    $("bf-sg-none").hidden = !$("bf-sg").hidden;
    // With the length and his lap known, no lines means no stop (12-14, his: a 20 minute race said "needs the length").
    $("bf-sg-none").textContent = (b.laps || b.minutes) && b.typicalLapS
      ? "No stop needed: the race fits in one tank." : "Needs the race's length and your lap here.";
    if ($("bf-sg").hidden) { trace = null; return; }
    // Best among the strategies he can drive as planned (12-27, his: Save a stop's saving isn't tested, so never "best"); the
    // costed rows below the plain ones (12-29, his), each group with its own best: the baseline isn't the plain rows' lap.
    const plain = lines.filter(l => !l.costed), costed = lines.filter(l => l.costed);
    const laps = lines[0].stintLaps.reduce((a, n) => a + n, 0);
    const bestOf = group => Math.min(...group.filter(l => l.strategy !== "oneStopFewer").map(l => l.totalS));
    const row = best => l => {
      let lap = 0;
      const segs = l.stintLaps.map((n, i) => { const from = lap + 1; lap += n;
        // Each stint's laps and its time at the strategy's lap (12-19, his: "stint durations in time as well as laps").
        const time = clockText(n * l.lapS);
        // The fuel window, hatched from the lap it opens to the stop (12-27, his: "a crossing pattern laps before the stint is due to end").
        const open = l.windowOpenLaps?.[i], inWindow = Number.isInteger(open) && open >= from && open < lap ? lap - open + 1 : 0; // a one-lap window is no room: none drawn
        const win = inWindow ? `<i class="sg-win" style="width:${(inWindow / n) * 100}%"></i>` : "";
        const said = inWindow ? `; fuel window opens lap ${open}` : "";
        return `<div class="sg-seg" style="flex:${n};background:${COLOURS[l.strategy]}" title="${esc(`${n} laps, about ${time} at ${lapText(l.lapS)}, ${l.fuelL[i].toFixed(1)} L${said}`)}">${win}<b>L${from}–${lap} · ${l.fuelL[i].toFixed(1)} L</b><span>${n} laps · ${time}</span></div>`; }).join("");
      let at = 0;
      const marks = l.stops.map((s, i) => { at += l.stintLaps[i];
        // The fuel he arrives in the box with (12-19, his: fuel at the milestones), then what the stop takes and costs.
        // One row per stop (12-27, his: "the second pit should be one line lower than the first"), aligned by where it falls.
        const side = at / laps > 0.75 ? ' class="end"' : at / laps < 0.25 ? ' class="start"' : "";
        return `<span${side} style="left:${(at / laps) * 100}%;--row:${i}">in with ${litres(l.arriveL?.[i])} · ${s.tyres ? "4 tyres" : "fuel"} · ${s.seconds.toFixed(0)} s</span>`; }).join("");
      const d = l.totalS - best;
      return `<div class="sg-row${isChosen(l.strategy, l.costed) ? " chosen" : ""}"><h3><i class="sg-sw" style="background:${COLOURS[l.strategy]}"></i>${esc(NAMES[l.strategy])} <em>${standing(l.strategy, d)} · at ${lapText(l.lapS)} · green ${litres(l.greenL)} · flag ${litres(l.finishL)}${priced(l)}</em>${raceButton(l.strategy, l.costed)}</h3>
        <div class="sg-bar">${segs}</div><div class="sg-stops" style="--rows:${Math.max(1, l.stops.length)}">${marks}</div></div>`;
    };
    const costedHead = `<h4 class="sg-group" title="The same strategies, each lap priced with the fuel aboard and the laps on the set against half a tank and mid-stint (your baseline, 12-29); the tyres go on where they pay, a set never past its life. Live, with the race plan saved on one of these, Soma prices the tyres again at each stop.">Priced with fuel weight and tyre wear <span class="bf-hint">Save the race plan on one and Soma prices the tyres again at each stop</span></h4>`;
    $("bf-stints").innerHTML = plain.map(row(bestOf(plain))).join("")
      + (costed.length ? costedHead + costed.map(row(bestOf(costed))).join("") : "");
    $("bf-sg-legend").innerHTML = plain.map(l => `<span><i class="sg-sw" style="background:${COLOURS[l.strategy]}"></i>${esc(NAMES[l.strategy])}</span>`).join("")
      + (lines.some(l => l.windowOpenLaps?.length) ? '<span><i class="sg-sw sg-sw-win"></i>Fuel window: box any lap in it without adding a stop</span>' : "");
    trace = { laps, lines: plain.map(l => {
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
  // Confirmed, the plan saved for this race length races it, with its stops as shown here (A1, 12-30).
  async function saveStrategy(strategy, confirmed, costed = false) {
    const c = combos[pick];
    if (!c || !NAMES[strategy]) return;
    try {
      const r = await fetch(`/api/strategy${askQuery(c, true)}`, { method: "POST", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ strategy, confirmed, costed }), signal: AbortSignal.timeout(10000) });
      if (!r.ok) throw new Error(`HTTP ${r.status}`);
      await loadPlans(); // the plan picker shows the plan's strategy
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
  $("bf-green").addEventListener("change", () => tidy("bf-green", () => greenLaps() === null ? 0 : { v: greenLaps() }, g => String(g.v)));
  $("bf-save").addEventListener("click", () => void savePlan()); // savePlan shows its own failures in the note
  $("bf-del").addEventListener("click", () => void deletePlan()); // deletePlan shows its own failures in the note
  // Any input after a save: the plan on screen isn't the saved one.
  for (const id of ["bf-len", "bf-qlen", "bf-qend", "bf-lead", "bf-tank", "bf-green", "bf-rlaps", "bf-timed", "bf-qlaps", "bf-qtimed", "bf-qfin", "bf-qflag", "bf-dry", "bf-wet", "bf-seq", "bf-together", "bf-qdn", "bf-qup"]) {
    $(id).addEventListener(id.startsWith("bf-qdn") || id.startsWith("bf-qup") ? "click" : "input", () => { dirty = true; showSaved(); });
  }
  $("bf-live").addEventListener("click", () => { follow = true; if (liveIndex() >= 0) choose(liveIndex()); });
  document.addEventListener("soma:status", e => {
    takeGrid(e.detail);
    if (loaded) showGrid();
    void watch(e.detail); // watch shows its own failures in the note
  });

  for (const id of ["bf-rlaps", "bf-timed", "bf-dry", "bf-wet"]) $(id).addEventListener("change", () => draw(true));
  for (const id of ["bf-seq", "bf-together"]) $(id).addEventListener("change", () => { pitsPicked = $("bf-together").checked ? "together" : "fuel"; void draw(true); });
  for (const el of document.querySelectorAll('input[name="bf-sg"]')) el.addEventListener("change", () => { $("bf-confirm").checked = false; saveStrategy(el.value, false); });
  $("bf-confirm").addEventListener("change", () => saveStrategy(document.querySelector('input[name="bf-sg"]:checked')?.value ?? "fullThenEvenSpare", $("bf-confirm").checked));
  $("bf-stints").addEventListener("click", e => {
    const b = e.target.closest("[data-race]"), s = b?.dataset.race, costed = b?.dataset.costed === "1";
    if (s) saveStrategy(s, !(isChosen(s, costed) && chosen.confirmed), costed);
  });
  $("bf-trace").addEventListener("pointermove", traceHover);
  $("bf-trace").addEventListener("pointerleave", () => { hover = -1; $("bf-tip").hidden = true; drawTrace(); });
  const traceSize = new ResizeObserver(drawTrace);
  traceSize.observe($("bf-trace"));
  // Every box redraws as he types, once he pauses (a new qualifying length resets his run).
  for (const id of ["bf-len", "bf-qlen", "bf-qend", "bf-tank", "bf-green", "bf-lead"]) {
    $(id).addEventListener("input", () => { if (id === "bf-qlen") qrun = null; clearTimeout(typing); typing = setTimeout(() => draw(true), 400); });
  }
  for (const id of ["bf-qlaps", "bf-qtimed", "bf-qfin", "bf-qflag"]) $(id).addEventListener("change", () => { qrun = null; void draw(true); });
  for (const id of ["bf-rlaps", "bf-timed", "bf-tank"]) $(id).addEventListener("input", showReach); // the tank's reach follows at once
  $("bf-qdn").addEventListener("click", () => stepRun(-1));
  $("bf-qup").addEventListener("click", () => stepRun(1));
  document.querySelector('.tabs button[data-page="briefing"]').addEventListener("click", open);
  if (!document.querySelector('section[data-page="briefing"]').hidden) open();
})();
