// Pit wall for watching a race back (12-30, his): "when I do watch the race back, I can run that while I watch the race. So I can
// see what Soma thinks the numbers are in terms of strategies and other race outlooks versus what's actually happening on track."
// One file for both pages: /pitwall (the wall, his video docked, floating over it, or popped out) and /pitwall-video.html (the
// pop-out window, for a second monitor). The wall follows the video's clock, so any playback speed works. Sync: one point per
// session, { yt: video seconds, rec: session seconds }, and recT = rec + (ytNow - yt). The sums are Soma's (/api/pitwall);
// this only asks, lines up and draws. His videos and their points are saved in Soma too (12-30, his: "As soon as I paste that
// link into a recording, that needs to be saved"): a video covers one or more recordings, and picking one loads its video. The
// browser keeps only how the page looks (where the video plays, the PiP box). The pure part at the top is exported for node tests.
(() => {
  "use strict";

  // ---------- Pure: limits, parsing, sync math, formatting (no DOM) ----------

  // Rule 3: caps on everything read from outside.
  const LIMITS = Object.freeze({
    bodyChars: 96e6, turns: 64, frames: 100000, carsPerFrame: 128, calls: 5000, stops: 2000, classes: 32, carMeta: 128,
    recordings: 500, sessionsPer: 16, laps: 2000, cautions: 300, marks: 1500, events: 6000, incidents: 500,
    // Soma's own caps (PitWallVideos): videos a recording lists, recordings a video covers, sync points a video keeps; and the
    // most points the one-time move out of the browser sends (its old caps, 50 videos of 12).
    videos: 50, recordingsPer: 12, anchorsPer: 48, migrate: 600,
    // His inputs, a tenth apart (Soma's PitWallInputs.MaxSamples); a track map's points; maps kept.
    samples: 864000, mapPoints: 20000, maps: 4,
  });
  // A car's row in a frame (the contract's order).
  const C = Object.freeze({ IDX: 0, POS: 1, CLASS_POS: 2, LAPS: 3, PCT: 4, GAP: 5, LAST: 6, BEST: 7, TYPICAL: 8, STOPS: 9, STATE: 10, RACE_GAP: 11 });
  const STATE = Object.freeze({ TRACK: 0, PIT_ROAD: 1, STALL: 2, OFF: 3, GONE: 4 });
  const DASH = "–";
  const READ_STALE_MS = 1500; // a video read older than this isn't run forward: the source has gone quiet
  const READ_SNAP_S = 0.5, READ_PULL = 0.2; // a read further off than this is a seek; a nearer one moves the clock a fifth of the way
  const ID_RE = /^[A-Za-z0-9_-]{11}$/;
  const KEY_RE = /^\d{8}-\d{6}$/; // a recording's name, 20261229-190919 (PitWallSource.IsKey)
  const MAX_SECONDS = 7 * 86400; // a sync point's times (PitWallVideos.MaxSeconds)
  const COLOUR_RE = /^#(?:[0-9a-f]{3}|[0-9a-f]{6})$/i;

  const num = v => typeof v === "number" && Number.isFinite(v);
  const numOr = (v, d) => num(v) ? v : d;
  const int = v => Number.isInteger(v);
  const str = v => typeof v === "string" ? v : null;
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

  /** The YouTube video id in a link (watch?v=, youtu.be/, /live/, /embed/, /shorts/) or a bare id; null if there's none. */
  function parseVideoId(text) {
    if (typeof text !== "string") return null;
    const s = text.trim();
    if (ID_RE.test(s)) return s;
    const href = /^[a-z]+:\/\//i.test(s) ? s : `https://${s}`;
    if (!URL.canParse(href)) return null;
    const u = new URL(href), host = u.hostname.replace(/^(?:www\.|m\.|music\.)/, "");
    let id = null;
    if (host === "youtu.be") id = u.pathname.split("/")[1] ?? null;
    else if (host === "youtube.com" || host === "youtube-nocookie.com") {
      const m = u.pathname.match(/^\/(?:live|embed|shorts|v)\/([^/]+)/);
      id = u.searchParams.get("v") ?? (m ? m[1] : null);
    }
    return id && ID_RE.test(id) ? id : null;
  }

  /** Session seconds at a video time, by a linked point. */
  const toRec = (a, yt) => a.rec + (yt - a.yt);
  /** Video seconds at a session time, by a linked point (the inverse). */
  const toYt = (a, rec) => a.yt + (rec - a.rec);

  /** The video's time now, run forward from the last read while it plays (reads come about 5 a second). */
  function extrapolate(read, nowMs) {
    if (!read || !num(read.yt)) return null;
    if (!read.playing) return read.yt;
    const ms = Math.min(Math.max(0, nowMs - read.atMs), READ_STALE_MS);
    return read.yt + ms / 1000 * numOr(read.rate, 1);
  }

  /** A new read of the video's clock, steadied (12-31, his: "the inputs graph is jittery"): playing on at the same speed, a read
   *  within READ_SNAP_S of where the last one runs to only pulls the clock READ_PULL of the way, so the player's uneven reads
   *  don't shake the wall; a pause, a speed change, a seek or a stale read is taken as it is. */
  function steadyRead(prev, next) {
    if (!prev || !next || !prev.playing || !next.playing || prev.rate !== next.rate || next.atMs - prev.atMs > READ_STALE_MS) return next;
    const ran = extrapolate(prev, next.atMs), off = next.yt - ran;
    return Math.abs(off) > READ_SNAP_S ? next : { ...next, yt: ran + off * READ_PULL };
  }

  /** The session the video is in at ytNow: of the points whose session had begun by then (its session time there is 0 or more),
   *  the one latest in the video; before them all, the earliest; null with none. A point is often at the green, so "latest at or
   *  before ytNow" put a race's grid and formation lap in the session before it (12-31, his: "for some reason it switches
   *  sessions"). */
  function pickAnchor(list, ytNow) {
    if (!Array.isArray(list) || list.length === 0 || !num(ytNow)) return null;
    let best = null, first = null;
    for (const a of list.slice(0, LIMITS.anchorsPer * 4)) {
      if (!num(a?.yt) || !num(a?.rec)) continue;
      if (!first || a.yt < first.yt) first = a;
      if (toRec(a, ytNow) >= 0 && (!best || a.yt > best.yt)) best = a;
    }
    return best ?? first;
  }

  /** The last index whose item's t is at or before t (items sorted by t); -1 before the first. Binary search, bounded. */
  function indexAtOrBefore(items, t) {
    if (!Array.isArray(items) || items.length === 0 || !num(t)) return -1;
    let lo = 0, hi = items.length - 1;
    if (items[0].t > t) return -1;
    for (let guard = 0; guard < 64 && lo < hi; guard++) {
      const mid = (lo + hi + 1) >> 1;
      if (items[mid].t <= t) lo = mid; else hi = mid - 1;
    }
    return lo;
  }

  function clockText(s) {
    if (!num(s)) return DASH;
    const a = Math.floor(Math.abs(s)), h = Math.floor(a / 3600), m = Math.floor(a % 3600 / 60), sec = a % 60;
    const pad = v => String(v).padStart(2, "0");
    const body = h ? `${h}:${pad(m)}:${pad(sec)}` : `${m}:${pad(sec)}`;
    return s < 0 ? `−${body}` : body;
  }
  const lapTime = s => !num(s) || s <= 0 ? DASH : s >= 60 ? `${Math.floor(s / 60)}:${(s % 60).toFixed(3).padStart(6, "0")}` : s.toFixed(3);
  const fixed = (v, d) => num(v) ? v.toFixed(d) : DASH;
  const signed = (v, d) => !num(v) ? DASH : `${v >= 0 ? "+" : "−"}${Math.abs(v).toFixed(d)}`;
  const rateText = r => num(r) ? `${Number(r.toFixed(2))}×` : DASH;

  // ---------- Pure: the timeline's shape, checked where it crosses in ----------

  const goodRow = r => Array.isArray(r) && r.length >= 11 && int(r[C.IDX]) && r[C.IDX] >= 0;
  const goodPred = p => Array.isArray(p) && p.length >= 2 && int(p[0]) && int(p[1]);
  const obj = v => v !== null && typeof v === "object" && !Array.isArray(v) ? v : null;

  /** One frame, cleaned: null when it has no time. Malformed car rows are dropped; counted in bad. */
  function cleanFrame(f, bad) {
    if (!obj(f) || !num(f.t)) return null;
    const cars = Array.isArray(f.cars) ? f.cars.slice(0, LIMITS.carsPerFrame) : [];
    const goodCars = cars.filter(goodRow);
    bad.rows += cars.length - goodCars.length;
    const preds = Array.isArray(f.predicted) ? f.predicted.slice(0, LIMITS.carsPerFrame).filter(goodPred) : [];
    return {
      t: f.t, flag: str(f.flag) ?? "other", lapsLeft: numOr(f.lapsLeft, null), timeLeftS: numOr(f.timeLeftS, null),
      weather: obj(f.weather), me: obj(f.me), cars: goodCars, predicted: preds,
    };
  }

  function cleanFrames(raw, bad) {
    if (!Array.isArray(raw) || raw.length === 0) throw new Error("This session has no frames to show.");
    if (raw.length > LIMITS.frames) throw new Error(`This session has ${raw.length} frames, more than the ${LIMITS.frames} the page draws.`);
    const frames = [];
    for (const f of raw) {
      const c = cleanFrame(f, bad);
      if (c) frames.push(c); else bad.frames++;
    }
    if (frames.length === 0) throw new Error("None of this session's frames has a time.");
    const sorted = frames.every((f, i) => i === 0 || frames[i - 1].t <= f.t);
    if (!sorted) { bad.unsorted = true; frames.sort((a, b) => a.t - b.t); }
    return frames;
  }

  function cleanClasses(raw) {
    const map = new Map();
    for (const c of Array.isArray(raw) ? raw.slice(0, LIMITS.classes) : []) {
      if (!obj(c) || !int(c.id)) continue;
      map.set(c.id, { id: c.id, name: str(c.name) ?? `Class ${c.id}`, color: COLOUR_RE.test(c.color ?? "") ? c.color : "#9aa7b3" });
    }
    return map;
  }

  function cleanCars(raw) {
    const map = new Map();
    for (const c of Array.isArray(raw) ? raw.slice(0, LIMITS.carMeta) : []) {
      if (!obj(c) || !int(c.idx)) continue;
      map.set(c.idx, {
        idx: c.idx, number: str(c.number) ?? String(c.idx), name: str(c.name) ?? "", short: str(c.short) ?? str(c.name) ?? `#${c.idx}`,
        classId: int(c.classId) ? c.classId : -1, irating: numOr(c.irating, null), licence: str(c.licence), startPos: numOr(c.startPos, null),
        model: str(c.model) ?? "",
      });
    }
    return map;
  }

  const byT = (a, b) => a.t - b.t;
  function cleanCalls(raw) {
    return (Array.isArray(raw) ? raw.slice(0, LIMITS.calls) : [])
      .filter(c => obj(c) && num(c.t) && typeof c.text === "string")
      .map(c => ({ t: c.t, who: c.who === "spotter" ? "spotter" : "engineer", text: c.text })).sort(byT);
  }
  function cleanStops(raw) {
    return (Array.isArray(raw) ? raw.slice(0, LIMITS.stops) : [])
      .filter(s => obj(s) && num(s.t) && int(s.idx))
      .map(s => ({ idx: s.idx, t: s.t, lap: int(s.lap) ? s.lap : null, stationaryS: numOr(s.stationaryS, null), fuelL: numOr(s.fuelL, null), tyres: str(s.tyres), predLap: null }))
      .sort(byT);
  }

  /** His lap crossings, from his own row's laps done: where the "Lap" jumps land. */
  function lapCrossings(frames, me) {
    const out = [];
    let last = null;
    for (const f of frames) {
      const row = f.cars.find(r => r[C.IDX] === me);
      const laps = row ? row[C.LAPS] : null;
      if (num(laps) && num(last) && laps > last && out.length < LIMITS.laps) out.push({ lap: laps, t: f.t });
      if (num(laps)) last = laps;
    }
    return out;
  }

  /** Caution periods from the frames' flags. */
  function cautionSpans(frames) {
    const out = [];
    let from = null;
    for (const f of frames) {
      if (f.flag === "caution" && from === null) from = f.t;
      if (f.flag !== "caution" && from !== null) { if (out.length < LIMITS.cautions) out.push({ from, to: f.t }); from = null; }
    }
    if (from !== null && out.length < LIMITS.cautions) out.push({ from, to: frames[frames.length - 1].t });
    return out;
  }

  /** Each stop gets the lap Soma predicted for it in the frame just before it; stops grouped by car. */
  function attachPredictions(tl) {
    const byCar = new Map();
    for (const s of tl.stops) {
      const i = indexAtOrBefore(tl.frames, s.t - tl.stepS / 2);
      const p = i >= 0 ? tl.frames[i].predicted.find(x => x[0] === s.idx) : null;
      s.predLap = p ? p[1] : null;
      if (!byCar.has(s.idx)) byCar.set(s.idx, []);
      byCar.get(s.idx).push(s);
    }
    return byCar;
  }

  /** The timeline as the page uses it, or an Error naming what's wrong. Malformed parts are dropped and counted in bad. */
  function validateTimeline(raw) {
    if (!obj(raw)) throw new Error("The pit wall data isn't an object.");
    if (!int(raw.me)) throw new Error("The pit wall data doesn't say which car is yours.");
    const bad = { frames: 0, rows: 0, unsorted: false };
    const frames = cleanFrames(raw.frames, bad);
    const startS = numOr(raw.startS, frames[0].t), endS = numOr(raw.endS, frames[frames.length - 1].t);
    if (!(endS > startS)) throw new Error("The session ends before it starts.");
    const tl = {
      key: str(raw.key) ?? "", session: int(raw.session) ? raw.session : null, type: str(raw.type) ?? "", track: str(raw.track) ?? "",
      startS, endS, greenS: numOr(raw.greenS, null), checkeredS: numOr(raw.checkeredS, null), stepS: num(raw.stepS) && raw.stepS > 0 ? raw.stepS : 1,
      me: raw.me, classMap: cleanClasses(raw.classes), carMap: cleanCars(raw.cars), frames, calls: cleanCalls(raw.calls), stops: cleanStops(raw.stops), bad,
    };
    tl.trackId = int(raw.trackId) && raw.trackId > 0 ? raw.trackId : null;
    tl.inputs = cleanInputs(raw.inputs);
    tl.laps = lapCrossings(frames, tl.me);
    tl.myLaps = myLaps(frames, tl.me);
    tl.cautions = cautionSpans(frames);
    tl.stopsByCar = attachPredictions(tl);
    return tl;
  }

  function validateSessions(raw) {
    if (!obj(raw) || !Array.isArray(raw.recordings)) throw new Error("Soma's list of recordings isn't the shape this page reads.");
    return raw.recordings.slice(0, LIMITS.recordings).filter(r => obj(r) && typeof r.key === "string" && r.key).map(r => ({
      key: r.key, label: str(r.label) ?? r.key, videos: int(r.videos) && r.videos > 0 ? r.videos : 0,
      sessions: (Array.isArray(r.sessions) ? r.sessions.slice(0, LIMITS.sessionsPer) : []).filter(s => obj(s) && int(s.num))
        .map(s => ({ num: s.num, type: str(s.type) ?? "", label: str(s.label) ?? str(s.type) ?? `Session ${s.num}` })),
    })).filter(r => r.sessions.length > 0);
  }

  /** A typed time in seconds: s, m:ss or h:mm:ss (decimals allowed in the last part), a leading − or - for before; null if it
   *  isn't one. Minutes and seconds after the first part are under 60. */
  function parseClock(text) {
    if (typeof text !== "string") return null;
    const m = text.trim().replace(/^[−–]/, "-").match(/^(-?)(\d{1,6}(?:\.\d+)?|\d{1,4}:\d{1,2}(?:\.\d+)?|\d{1,3}:\d{1,2}:\d{1,2}(?:\.\d+)?)$/);
    if (!m) return null;
    const parts = m[2].split(":").map(Number);
    if (parts.slice(1).some(p => p >= 60)) return null;
    const s = parts.reduce((acc, p) => acc * 60 + p, 0);
    return Number.isFinite(s) && s <= MAX_SECONDS ? (m[1] ? -s : s) : null;
  }

  // ---------- Pure: his inputs (12-30, his: "gas/brake/wheel inputs ... and gear indicator i suppose as well") ----------

  const INPUT_COLS = Object.freeze(["throttle", "brake", "steerDeg", "gear", "kph", "abs"]);

  /** Soma's columns of his inputs, a sample every stepS from t0: all the same length and capped, each value a whole number or
   *  null; null for none or anything malformed (the panel then says the recording has none). */
  function cleanInputs(raw) {
    const o = obj(raw);
    if (!o || !num(o.t0) || !num(o.stepS) || o.stepS <= 0) return null;
    const n = Array.isArray(o.throttle) ? o.throttle.length : 0;
    if (n === 0 || n > LIMITS.samples || !INPUT_COLS.every(k => Array.isArray(o[k]) && o[k].length === n)) return null;
    const col = k => o[k].map(v => (int(v) ? v : null));
    return { t0: o.t0, step: o.stepS, n, lock: int(o.lockDeg) && o.lockDeg > 0 ? o.lockDeg : null,
      throttle: col("throttle"), brake: col("brake"), steer: col("steerDeg"), gear: col("gear"), kph: col("kph"), abs: col("abs") };
  }

  /** His inputs at time t, smoothed between the tenths (the pedals, wheel and speed; gear and ABS as the tenth before); null
   *  outside the samples. */
  function inputAt(inp, t) {
    if (!inp || !num(t)) return null;
    const x = (t - inp.t0) / inp.step;
    if (x < 0 || x > inp.n - 1) return null;
    const i = Math.floor(x), j = Math.min(inp.n - 1, i + 1), f = x - i;
    const lerp = c => (num(c[i]) && num(c[j]) ? c[i] + (c[j] - c[i]) * f : c[i]);
    return { throttle: lerp(inp.throttle), brake: lerp(inp.brake), steer: lerp(inp.steer), kph: lerp(inp.kph), gear: inp.gear[i], abs: inp.abs[i] === 1 };
  }

  /** "R", "N" or the gear; a dash with none. */
  const gearText = g => (int(g) ? (g < 0 ? "R" : g === 0 ? "N" : String(g)) : DASH);

  // ---------- Pure: the session's events, for the Events list (12-30, his: "click green flag and it'll jump to that moment") ----------

  // The kinds an Events chip shows or hides (the flags always show), in the list's order at one moment.
  const EVENT_KINDS = Object.freeze(["mine", "caution", "incident", "lap", "car"]);
  const KIND_ORDER = Object.freeze({ flag: 0, caution: 1, mine: 2, incident: 3, lap: 4, car: 5 });

  /** The first frame time at or after `from` whose flag is `flag`; null if none. */
  function firstFlag(frames, flag, from) {
    for (let i = Math.max(0, indexAtOrBefore(frames, from)); i < frames.length; i++) if (frames[i].flag === flag && frames[i].t >= from) return frames[i].t;
    return null;
  }

  /** Green, white and checkered, and each caution's start and end (an end the data never reaches isn't listed). */
  function flagEvents(tl) {
    const out = [], last = tl.frames[tl.frames.length - 1].t;
    if (num(tl.greenS)) out.push({ t: tl.greenS, kind: "flag", text: "Green flag" });
    for (const c of tl.cautions) {
      out.push({ t: c.from, kind: "caution", text: "Caution" });
      if (c.to < last) out.push({ t: c.to, kind: "caution", text: "Green again", detail: `after ${clockText(c.to - c.from)}` });
    }
    const white = firstFlag(tl.frames, "white", tl.startS), checkered = num(tl.checkeredS) ? tl.checkeredS : firstFlag(tl.frames, "checkered", tl.startS);
    if (num(white)) out.push({ t: white, kind: "flag", text: "White flag" });
    if (num(checkered)) out.push({ t: checkered, kind: "flag", text: "Checkered flag" });
    return out;
  }

  /** When his car is back on track after a stop: the first frame after it's been off the track; null if the data ends first. */
  function stopOut(tl, stop) {
    let wasIn = false;
    for (let i = Math.max(0, indexAtOrBefore(tl.frames, stop.t)); i < tl.frames.length; i++) {
      const row = tl.frames[i].cars.find(r => r[C.IDX] === tl.me);
      if (row && row[C.STATE] !== STATE.TRACK) wasIn = true;
      else if (row && wasIn) return tl.frames[i].t;
    }
    return null;
  }

  /** His stops, in and out; every other car's, named, his class before the others at the same moment. */
  function stopEvents(tl) {
    const out = [], myClass = tl.carMap.get(tl.me)?.classId ?? -1;
    for (const s of tl.stops) {
      const lap = int(s.lap) ? `lap ${s.lap}` : "", still = num(s.stationaryS) ? `${s.stationaryS.toFixed(1)} s stopped` : "";
      if (s.idx === tl.me) {
        out.push({ t: s.t, kind: "mine", text: "Your stop: in", detail: lap });
        const back = stopOut(tl, s);
        if (num(back)) out.push({ t: back, kind: "mine", text: "Your stop: out", detail: [still, s.tyres].filter(Boolean).join(", ") });
        continue;
      }
      const m = tl.carMap.get(s.idx), classId = m?.classId ?? -1;
      out.push({ t: s.t, kind: "car", text: `${m ? `#${m.number} ${m.short}` : `Car ${s.idx}`} pits`, detail: [lap, still].filter(Boolean).join(", "), classId, mine: classId === myClass });
    }
    return out;
  }

  /** Each of his incidents: what it added and his total. */
  function incidentEvents(frames) {
    const out = [];
    let was = null;
    for (const f of frames) {
      const n = f.me?.incidents;
      if (!num(n)) continue;
      if (num(was) && n > was && out.length < LIMITS.incidents) out.push({ t: f.t, kind: "incident", text: `+${n - was}x`, detail: `${n}x total` });
      was = n;
    }
    return out;
  }

  /** The lap time iRacing posted for the lap he finished at `at`: his last lap once it changes, within 5 s of the line (iRacing
   *  posts it 1 to 2 s after); null if it didn't. */
  function postedLap(tl, at) {
    const mine = f => f.cars.find(r => r[C.IDX] === tl.me);
    const k = indexAtOrBefore(tl.frames, at), before = k > 0 ? mine(tl.frames[k - 1])?.[C.LAST] : null;
    for (let i = Math.max(0, k); i < tl.frames.length && tl.frames[i].t <= at + 5; i++) {
      const v = mine(tl.frames[i])?.[C.LAST];
      if (num(v) && v > 0 && v !== before) return v;
    }
    return null;
  }

  /** What happened in his lap from `from` to `to` (12-30, his: "show what happened on that lap, 1x, pit, caution, black flag,
   *  etc"): incidents, a pit visit (with the stop's length), a caution, his black flag or meatball, places in class. A lap with a
   *  pit visit or a caution isn't a fair lap time (clean false). */
  function lapSummary(tl, from, to) {
    const mine = f => f.cars.find(r => r[C.IDX] === tl.me);
    const i0 = Math.max(0, indexAtOrBefore(tl.frames, from)), i1 = Math.max(i0, indexAtOrBefore(tl.frames, to));
    let pit = false, caution = false, flag = "";
    for (let i = i0 + 1; i <= i1; i++) {
      const f = tl.frames[i], r = mine(f);
      if (r && (r[C.STATE] === STATE.PIT_ROAD || r[C.STATE] === STATE.STALL)) pit = true;
      if (f.flag === "caution") caution = true;
      if (f.me?.carFlag === "black" || (f.me?.carFlag === "meatball" && !flag)) flag = f.me.carFlag;
    }
    const a = tl.frames[i0], b = tl.frames[i1], ra = mine(a), rb = mine(b);
    const inc = num(a.me?.incidents) && num(b.me?.incidents) ? b.me.incidents - a.me.incidents : 0;
    const places = ra && rb && ra[C.CLASS_POS] > 0 && rb[C.CLASS_POS] > 0 ? ra[C.CLASS_POS] - rb[C.CLASS_POS] : 0;
    const stop = tl.stops.find(s => s.idx === tl.me && s.t > from && s.t <= to);
    const placeText = n => `${n > 0 ? "+" : "−"}${Math.abs(n)} place${Math.abs(n) > 1 ? "s" : ""}`;
    const tags = [inc > 0 ? `+${inc}x` : "", stop ? `pit${num(stop.stationaryS) ? ` ${Math.round(stop.stationaryS)} s` : ""}` : pit ? "pit" : "",
      caution ? "caution" : "", flag === "black" ? "black flag" : flag, places ? placeText(places) : ""].filter(Boolean);
    return { lapS: postedLap(tl, to), tags, clean: !pit && !caution };
  }

  /** Each lap he finished (12-30, his: "lap times next to these"): its time, then what happened in it; his best fair lap marked
   *  "best", a lap with a pit visit or a caution "muted". */
  function lapEvents(tl) {
    const out = [];
    let from = tl.greenS ?? tl.startS;
    for (const l of tl.laps) {
      const said = lapSummary(tl, from, l.t);
      out.push({ t: l.t, kind: "lap", text: `Lap ${l.lap}`, lapS: said.lapS, tags: said.tags, clean: said.clean });
      from = l.t;
    }
    const fair = out.filter(e => e.clean && num(e.lapS)).map(e => e.lapS), best = fair.length ? Math.min(...fair) : null;
    for (const e of out) {
      e.cls = e.clean ? (num(e.lapS) && e.lapS === best ? "best" : "") : "muted";
      e.detail = [num(e.lapS) ? lapTime(e.lapS) : "", ...e.tags].filter(Boolean).join(" · ");
    }
    return out;
  }

  /** The session's events in time order (rule 3: capped): flags and cautions, his stops, incidents and laps, other cars' stops. */
  function buildEvents(tl) {
    const all = [...flagEvents(tl), ...stopEvents(tl), ...incidentEvents(tl.frames), ...lapEvents(tl)].filter(e => num(e.t));
    const rank = e => KIND_ORDER[e.kind] * 2 + (e.kind === "car" && !e.mine ? 1 : 0);
    return all.sort((a, b) => a.t - b.t || rank(a) - rank(b)).slice(0, LIMITS.events);
  }

  /** The events a set of chips shows ({ mine: true, ... }); the flags always. */
  const shownEvents = (events, on) => events.filter(e => e.kind === "flag" || on?.[e.kind] !== false);

  // ---------- Pure: his saved videos (Soma's /api/pitwall/videos) ----------

  /** "20261229-190919|2" into its recording and session; null when it isn't one. */
  function splitAnchorId(id) {
    const m = typeof id === "string" ? id.match(/^(\d{8}-\d{6})\|(\d{1,2})$/) : null;
    return m ? { key: m[1], session: Number(m[2]) } : null;
  }
  const goodTimes = a => obj(a) && num(a.yt) && num(a.rec) && a.yt >= 0 && a.yt <= MAX_SECONDS && Math.abs(a.rec) <= MAX_SECONDS;

  /** A video as Soma answers it, as the page uses it: { id, recordings, anchors: [{ id: "key|session", yt, rec }] }; null if it
   *  isn't one. Points for a recording it doesn't cover are dropped, as Soma drops them. */
  function cleanVideo(raw) {
    if (!obj(raw) || !ID_RE.test(raw.id ?? "")) return null;
    const recordings = (Array.isArray(raw.recordings) ? raw.recordings.slice(0, LIMITS.recordingsPer) : []).filter(k => KEY_RE.test(k ?? ""));
    const anchors = Object.entries(obj(raw.anchors) ?? {}).slice(0, LIMITS.anchorsPer)
      .filter(([id, a]) => recordings.includes(splitAnchorId(id)?.key) && goodTimes(a)).map(([id, a]) => ({ id, yt: a.yt, rec: a.rec }));
    return { id: raw.id, recordings: [...new Set(recordings)], anchors };
  }

  /** A recording's videos, the most recently used first (Soma's order). */
  function validateVideos(raw) {
    if (!obj(raw) || !Array.isArray(raw.videos)) throw new Error("Soma's list of videos isn't the shape this page reads.");
    return raw.videos.slice(0, LIMITS.videos).map(cleanVideo).filter(Boolean);
  }

  /** The video with one session's point set (point) or cleared (null): what the page shows while Soma saves it. */
  function withAnchor(video, id, point) {
    if (!video || !splitAnchorId(id)) return video;
    const anchors = video.anchors.filter(a => a.id !== id);
    if (point && goodTimes(point)) anchors.push({ id, yt: point.yt, rec: point.rec });
    const key = splitAnchorId(id).key, recordings = point && !video.recordings.includes(key) ? [...video.recordings, key] : video.recordings;
    return { ...video, recordings, anchors };
  }

  /** The points this browser kept before Soma did ({ [videoId]: { ["key|session"]: { yt, rec } } }), as Soma's anchor asks;
   *  anything malformed is left out. */
  function migrationAsks(raw) {
    const asks = [];
    for (const [id, forVideo] of Object.entries(obj(raw) ?? {}).slice(0, LIMITS.videos)) {
      if (!ID_RE.test(id)) continue;
      for (const [at, a] of Object.entries(obj(forVideo) ?? {}).slice(0, LIMITS.anchorsPer)) {
        const where = splitAnchorId(at);
        if (where && goodTimes(a) && asks.length < LIMITS.migrate) asks.push({ id, key: where.key, session: where.session, yt: a.yt, rec: a.rec });
      }
    }
    return asks;
  }

  /** The fuel bar's parts (12-30, his: "maybe a hollow bar to show the whole time"): the outline is the race left, the fill his
   *  laps of fuel, the tick the plan's next stop, each a percent of the longer of race and fuel; null without both numbers. */
  function fuelBarParts(lapsLeft, lapsOfFuel, lap, nextStopLap) {
    if (!num(lapsLeft) || !num(lapsOfFuel) || lapsLeft <= 0 || lapsOfFuel < 0) return null;
    const max = Math.max(lapsLeft, lapsOfFuel), pct = v => Math.max(0, Math.min(v, max)) / max * 100;
    const stopIn = int(nextStopLap) && int(lap) ? nextStopLap - lap : null;
    return { race: pct(lapsLeft), fuel: pct(lapsOfFuel), tick: num(stopIn) && stopIn >= 0 && stopIn <= max ? pct(stopIn) : null, short: lapsLeft - lapsOfFuel };
  }

  /** A traced map's box ({ x0, y0, w, h, pad }) for the SVG's viewBox; null for a map too small to draw. */
  function mapFrame(points) {
    if (!Array.isArray(points) || points.length < 10 || points.length > LIMITS.mapPoints || !points.every(p => Array.isArray(p) && num(p[0]) && num(p[1]))) return null;
    let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
    for (const [x, y] of points) { x0 = Math.min(x0, x); y0 = Math.min(y0, y); x1 = Math.max(x1, x); y1 = Math.max(y1, y); }
    const w = x1 - x0 || 1, h = y1 - y0 || 1;
    return { x0, y0, w, h, pad: Math.max(w, h) * 0.06 };
  }

  /** Where a car is on the map at a fraction u (0 to 1) of the way from one frame's lap fraction to the next's, the short way
   *  round the line: the map's points are evenly spread over the lap. */
  function dotAt(points, p0, p1, u) {
    if (!num(p0)) return null;
    let d = num(p1) ? p1 - p0 : 0;
    if (d < -0.5) d += 1; else if (d > 0.5) d -= 1;
    const p = (((p0 + d * u) % 1) + 1) % 1;
    return points[Math.min(points.length - 1, Math.round(p * points.length) % points.length)];
  }

  // ---------- Pure: his predicted lap (12-31, his: "can we get a predicted lap time somewhere?") ----------

  /** His laps from the frames: each lap's start (the line, timed between the frames either side of it, not the second after), its
   *  time (iRacing's own last lap when it says one within 5 s of the line, else the two crossings apart), when it first went
   *  through the pits or under a caution, and its trace of [share of the lap, seconds into it]. */
  function myLaps(frames, me) {
    const out = [];
    let cur = null, prev = null, done = null;
    for (const f of Array.isArray(frames) ? frames : []) {
      const row = f.cars.find(r => r[C.IDX] === me);
      if (!row || !num(row[C.LAPS]) || !num(row[C.PCT])) { prev = null; continue; }
      const t = f.t, pct = row[C.PCT], dirty = row[C.STATE] === STATE.PIT_ROAD || row[C.STATE] === STATE.STALL || f.flag === "caution";
      if (done && t - done.end <= 5 && num(row[C.LAST]) && Math.abs(row[C.LAST] - done.time) < 0.5) { done.time = row[C.LAST]; done = null; }
      if (prev && row[C.LAPS] === prev.laps + 1 && out.length < LIMITS.laps) {
        const span = 1 - prev.pct + pct, at = span > 0 && span < 0.5 ? prev.t + ((t - prev.t) * (1 - prev.pct)) / span : t;
        if (cur) { cur.end = at; cur.time = at - cur.start; cur.trace.push([1, cur.time]); out.push(cur); done = cur; }
        cur = { lap: row[C.LAPS] + 1, start: at, end: null, time: null, dirtyAt: null, trace: [[0, 0]] };
      }
      if (cur && cur.trace.length < 4000) {
        if (pct > cur.trace[cur.trace.length - 1][0] && pct < 1) cur.trace.push([pct, t - cur.start]);
        if (dirty && cur.dirtyAt === null) cur.dirtyAt = t;
      }
      prev = { t, laps: row[C.LAPS], pct };
    }
    if (cur && out.length < LIMITS.laps) out.push(cur);
    return out;
  }

  /** Seconds into a lap at share p, read off its trace (shares only rise in it); null past its ends. */
  function elapsedAt(trace, p) {
    if (!Array.isArray(trace) || trace.length < 2 || !num(p)) return null;
    const j = trace.findIndex(x => x[0] >= p);
    if (j <= 0) return j === 0 ? trace[0][1] : null;
    const [p0, e0] = trace[j - 1], [p1, e1] = trace[j];
    return p1 > p0 ? e0 + ((e1 - e0) * (p - p0)) / (p1 - p0) : e1;
  }

  /** At session time t, share p of his lap: the lap he's on, its predicted time (his best clean lap so far, plus how far he is up
   *  or down on it at this point of the track), that gap, and the best; why there's none when there isn't. */
  function predictAt(laps, t, p) {
    if (!Array.isArray(laps) || !num(t) || !num(p)) return null;
    const cur = laps.findLast(l => l.start <= t && (l.end === null || l.end > t));
    if (!cur) return { why: "before his first lap" };
    if (cur.dirtyAt !== null && cur.dirtyAt <= t) return { lap: cur.lap, why: "a pit or caution lap" };
    const best = laps.filter(l => l.end !== null && l.end <= t && l.dirtyAt === null && num(l.time)).reduce((a, l) => (!a || l.time < a.time ? l : a), null);
    if (!best) return { lap: cur.lap, why: "after a clean lap" };
    const ref = elapsedAt(best.trace, p);
    if (!num(ref)) return { lap: cur.lap, why: "" };
    const delta = t - cur.start - ref;
    return { lap: cur.lap, predicted: best.time + delta, delta, best: best.time, bestLap: best.lap };
  }

  // ---------- Pure: panels sized by hand (12-31, his: "i keep wanting to resize the panels manually") ----------

  // Rule 3: the grid's tracks a side; the smallest a column or row is dragged to.
  const LAYOUT = Object.freeze({ tracks: 8, minColPx: 200, minRowPx: 90 });

  /** The grid's areas row by row from the computed grid-template-areas ('"a b" "c d"'); [] with none, a ragged one, or past the cap. */
  function parseAreas(text) {
    const rows = String(text ?? "").match(/"[^"]*"/g) ?? [];
    if (rows.length === 0 || rows.length > LAYOUT.tracks) return [];
    const out = rows.map(r => r.slice(1, -1).trim().split(/\s+/));
    return out.every(r => r.length === out[0].length && r.length <= LAYOUT.tracks) ? out : [];
  }

  /** Calls each(a, b) for every run of indices 0..n-1 where on(i) holds, a to b inclusive. */
  function eachRun(n, on, each) {
    let start = -1;
    for (let i = 0; i <= Math.min(n, LAYOUT.tracks); i++) {
      const yes = i < n && on(i);
      if (yes && start < 0) start = i;
      if (!yes && start >= 0) { each(start, i - 1); start = -1; }
    }
  }

  /** Where a gap can be dragged: between columns c and c+1 over the rows whose panels differ either side, between rows r and r+1
   *  over the columns whose panels differ; not under the video's row, whose height is the video's (its column's width sets it). */
  function gutterRuns(areas) {
    const out = [], nR = areas.length, nC = nR ? areas[0].length : 0;
    for (let c = 0; c + 1 < nC; c++) eachRun(nR, r => areas[r][c] !== areas[r][c + 1], (a, b) => out.push({ kind: "col", i: c, from: a, to: b }));
    for (let r = 0; r + 1 < nR; r++) {
      if (areas[r].includes("video")) continue;
      eachRun(nC, c => areas[r][c] !== areas[r + 1][c], (a, b) => out.push({ kind: "row", i: r, from: a, to: b }));
    }
    return out;
  }

  /** Tracks i and i+1 with the gap between them moved d px: their sum kept, neither under min; as they were when it can't. */
  function moveGap(px, i, d, min) {
    if (!Array.isArray(px) || !int(i) || i < 0 || i + 1 >= px.length || !num(d) || !num(min)) return px;
    const sum = px[i] + px[i + 1];
    if (!(sum >= 2 * min)) return px;
    const a = Math.min(Math.max(px[i] + d, min), sum - min), out = px.slice();
    out[i] = a;
    out[i + 1] = sum - a;
    return out;
  }

  const PURE = {
    LIMITS, C, parseVideoId, toRec, toYt, extrapolate, pickAnchor, indexAtOrBefore, clockText, lapTime, signed,
    validateTimeline, validateSessions, lapCrossings, cautionSpans, buildEvents, shownEvents, EVENT_KINDS, parseClock, splitAnchorId, cleanVideo, validateVideos, withAnchor, migrationAsks,
    cleanInputs, inputAt, gearText, postedLap, lapSummary, lapEvents, fuelBarParts, mapFrame, dotAt, parseAreas, gutterRuns, moveGap, myLaps, elapsedAt, predictAt,
  };
  if (typeof module === "object" && module.exports) { module.exports = PURE; return; }

  // ---------- Browser: storage, YouTube, the video source ----------

  const $ = id => document.getElementById(id);
  const CHANNEL = "soma-pitwall";
  // How the page looks, kept in the browser; the videos and their points are Soma's. OLD: what the browser kept before (12-30),
  // moved into Soma once, then dropped.
  const KEYS = Object.freeze({
    mode: "soma.pitwall.mode", pip: "soma.pitwall.pip", pick: "soma.pitwall.pick", follow: "soma.pitwall.follow", events: "soma.pitwall.events", evLead: "soma.pitwall.evLead", tab: "soma.pitwall.tab",
    layout: "soma.pitwall.layout",
  });
  const OLD = Object.freeze({ anchors: "soma.pitwall.anchors", video: "soma.pitwall.video" });

  /** A stored value, or the fallback when it's missing or unreadable (said in the console, never thrown: the page still works). */
  function loadStored(key, fallback) {
    const s = localStorage.getItem(key);
    if (s === null) return fallback;
    try { return JSON.parse(s); } catch (e) { console.warn(`Pit wall: ${key} unreadable, using the default`, e); return fallback; }
  }
  const store = (key, v) => localStorage.setItem(key, JSON.stringify(v));

  /** Soma's answer to a request: its status and JSON body; refused past maxChars. A body that isn't JSON is an Error. */
  async function readAnswer(r, maxChars) {
    const len = Number(r.headers.get("content-length"));
    if (num(len) && len > maxChars) throw new Error(`Soma's answer is ${Math.round(len / 1e6)} MB, more than the page reads.`);
    const text = await r.text();
    if (text.length > maxChars) throw new Error("Soma's answer is more than the page reads.");
    return { status: r.status, ok: r.ok, body: text ? JSON.parse(text) : null };
  }

  async function getJson(url, ms, maxChars) {
    return readAnswer(await fetch(url, { signal: AbortSignal.timeout(ms) }), maxChars);
  }

  /** A change sent to Soma as JSON; Soma's answer, or an Error with its reason and status (400: the ask is wrong, it never will be). */
  async function sendJson(url, body) {
    const r = await readAnswer(await fetch(url, {
      method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(body), signal: AbortSignal.timeout(10000),
    }), 1e6);
    if (r.ok) return r.body;
    const e = new Error(str(r.body?.error) ?? `Soma answered ${r.status}.`);
    e.status = r.status;
    throw e;
  }

  // The one load of YouTube's player API, shared by every player on the page; cleared on failure so it can be tried again.
  let ytApi = null;
  function loadYouTubeApi() {
    if (ytApi) return ytApi;
    ytApi = new Promise((resolve, reject) => {
      if (window.YT?.Player) { resolve(window.YT); return; }
      const fail = msg => { clearTimeout(timer); ytApi = null; reject(new Error(msg)); };
      const timer = setTimeout(() => fail("YouTube's player didn't load in 20 s: check the internet connection, then load the video again."), 20000);
      window.onYouTubeIframeAPIReady = () => { clearTimeout(timer); resolve(window.YT); };
      const s = document.createElement("script");
      s.src = "https://www.youtube.com/iframe_api";
      s.onerror = () => fail("YouTube's player couldn't be loaded: check the internet connection, then load the video again.");
      document.head.append(s);
    });
    return ytApi;
  }

  const YT_ERRORS = { 2: "That isn't a YouTube video id.", 5: "YouTube's player failed in this browser.", 100: "YouTube says this video is private or gone.",
    101: "The video's owner doesn't allow it in other pages.", 150: "The video's owner doesn't allow it in other pages.", 153: "YouTube refused the embed: the page sent no referrer." };

  /** A YouTube player in host, read about 5 times a second by poll(). The embed sends its origin (and the page its referrer). */
  async function makeLocalSource(host, id, startS) {
    const YT = await loadYouTubeApi();
    const div = document.createElement("div");
    host.replaceChildren(div);
    const src = { kind: "local", id, ready: false, read: null, rates: [1], error: "", player: null };
    src.player = new YT.Player(div, {
      videoId: id, width: "100%", height: "100%",
      playerVars: { origin: location.origin, playsinline: 1, rel: 0, start: Math.max(0, Math.floor(numOr(startS, 0))) },
      events: { onReady: () => { src.ready = true; }, onError: e => { src.error = YT_ERRORS[e.data] ?? `YouTube's player stopped (error ${e.data}).`; } },
    });
    src.poll = now => pollPlayer(src, now);
    src.seek = yt => { if (src.ready) src.player.seekTo(Math.max(0, yt), true); };
    src.play = () => { if (src.ready) src.player.playVideo(); };
    src.pause = () => { if (src.ready) src.player.pauseVideo(); };
    src.setRate = r => { if (src.ready) src.player.setPlaybackRate(r); };
    src.load = (v, at) => { if (src.ready) { src.id = v; src.player.loadVideoById({ videoId: v, startSeconds: numOr(at, 0) }); } };
    src.destroy = () => { if (typeof src.player?.destroy === "function") src.player.destroy(); host.replaceChildren(); };
    return src;
  }

  function pollPlayer(src, now) {
    const p = src.player;
    if (!src.ready || typeof p?.getCurrentTime !== "function") return;
    const yt = p.getCurrentTime(), rate = p.getPlaybackRate(), state = p.getPlayerState();
    if (!num(yt) || !num(rate)) return;
    src.read = steadyRead(src.read, { yt, rate, playing: state === 1, atMs: now });
    const rates = p.getAvailablePlaybackRates();
    if (Array.isArray(rates) && rates.length) src.rates = rates.filter(num).slice(0, 16);
  }

  // ---------- The pop-out window (/pitwall-video.html) ----------

  /** The pop-out: the player fills the window, says its time on the channel and takes seek / play / pause / speed / load. */
  async function videoPage() {
    const q = new URLSearchParams(location.search), id = parseVideoId(q.get("v") ?? "");
    const note = $("pv-note");
    if (!id) { note.textContent = "No video: open this window from the pit wall's Pop out button."; return; }
    const ch = new BroadcastChannel(CHANNEL);
    let src = null;
    try { src = await makeLocalSource($("pv-player"), id, Number(q.get("t"))); } catch (e) { note.textContent = e.message; return; }
    note.hidden = true;
    if (q.get("play") === "1") waitThen(src, () => src.play());
    ch.onmessage = e => obeyWall(src, e.data);
    setInterval(() => {
      src.poll(performance.now());
      if (src.error) { note.hidden = false; note.textContent = src.error; }
      if (src.read) ch.postMessage({ type: "time", v: src.id, yt: src.read.yt, rate: src.read.rate, playing: src.read.playing, rates: src.rates });
    }, 200);
    addEventListener("pagehide", () => ch.postMessage({ type: "closed", v: src.id }));
  }

  function obeyWall(src, m) {
    if (!obj(m) || typeof m.type !== "string") return;
    if (m.type === "load" && parseVideoId(m.v ?? "") === m.v) { src.load(m.v, m.yt); return; }
    if (m.v !== src.id) return; // a command for another video
    if (m.type === "seek" && num(m.yt)) src.seek(m.yt);
    else if (m.type === "play") src.play();
    else if (m.type === "pause") src.pause();
    else if (m.type === "rate" && num(m.r)) src.setRate(m.r);
  }

  // ---------- The pit wall (/pitwall) ----------

  // The wall's state, shared by its parts:
  // recordings: Soma's list; tl: the session drawn (null while it loads); cache: the last two timelines by "key|session";
  // pickId: the session shown; follow: the session follows the video's linked points; video: his video shown, as Soma saved it
  // (cleanVideo; null with none), changed here first while Soma saves a point; keyVideos: the videos of the recording shown, the
  // latest first; mode: docked, pip, popout or none; source: where the video's time comes from (a player here, or the pop-out over
  // the channel); popup: the pop-out window; own: the wall's own clock (no video, or not linked yet); loading: the latest load, so a
  // late answer is dropped; videoLoads, writes: the same for a recording's videos and for points sent; drawn: each panel's last
  // HTML, so the DOM changes only when the text does; wasLinked / lastRecT: last tick's, for a smooth hand-over to the own clock;
  // seekAtMs: the last seek sent while dragging the strip; dragging: the strip is held; starting: the latest player start, so an
  // older one finishing late is thrown away; pickers: the session, video and add-to dropdowns; removeAtMs: when Remove was first
  // pressed (a second press within 5 s removes); events / evShown: the session's events and those the chips show; evOn: the chips;
  // evLead: a click starts this many seconds before its event; evAt: the highlighted one's index in evShown; evUserAtMs: when he last scrolled or touched the list (it isn't moved for 4 s).
  // maps: track maps by track id (capped); mapDots / mapPts: this session's dots and
  // map points; inRecT / drawnAtMs: the time and moment the inputs and map were last drawn.
  const S = {
    recordings: [], tl: null, cache: new Map(), pickId: "", follow: true, video: null, keyVideos: [], mode: "docked", source: null,
    popup: null, own: { recT: 0, atMs: 0, rate: 1, playing: false }, loading: 0, videoLoads: 0, writes: 0, drawn: new Map(),
    wasLinked: false, lastRecT: 0, seekAtMs: 0, dragging: false, lastKey: "", picker: null, vidPicker: null, addPicker: null,
    channel: null, starting: 0, removeAtMs: 0, events: [], evShown: [], evOn: {}, evLead: 3, evAt: -1, evUserAtMs: 0, hadVideo: false,
    maps: new Map(), mapDots: new Map(), mapPts: null, inRecT: null, drawnAtMs: 0,
  };
  const OWN_RATES = [0.5, 1, 2, 4, 8];
  const MODES = ["docked", "pip", "popout", "none"];

  function setStatus(text, warn = false) {
    const el = $("pw-status");
    el.textContent = text;
    el.classList.toggle("warn", warn);
  }
  function setHtml(el, html) {
    if (!el || S.drawn.get(el.id) === html) return;
    S.drawn.set(el.id, html);
    el.innerHTML = html;
  }
  function setText(el, text) { if (el && el.textContent !== text) el.textContent = text; }

  // The own clock: no video, or the video isn't linked to this session yet.
  const ownNow = now => S.own.playing ? S.own.recT + (now - S.own.atMs) / 1000 * S.own.rate : S.own.recT;
  function setOwn(recT, now, patch = {}) { S.own = { ...S.own, ...patch, recT, atMs: now }; }

  const videoId = () => S.video?.id ?? null;
  const anchorsOf = () => S.video?.anchors ?? [];
  const keyOf = id => String(id ?? "").split("|")[0];

  /** The linked point for the session shown, when his video is the clock. */
  function linkedAnchor() {
    if (!S.video || !S.source?.read || !S.pickId) return null;
    return anchorsOf().find(a => a.id === S.pickId) ?? null;
  }
  const videoNow = now => S.source ? extrapolate(S.source.read, now) : null;
  function currentRecT(now, anchor) {
    const yt = videoNow(now);
    return anchor && num(yt) ? toRec(anchor, yt) : ownNow(now);
  }

  /** Move the wall to a session time: the video seeks when linked, else the own clock moves. */
  function seekRec(target) {
    if (!S.tl || !num(target)) return;
    const t = Math.min(Math.max(target, S.tl.startS), S.tl.endS), now = performance.now(), a = linkedAnchor();
    if (!a) { setOwn(t, now); return; }
    const yt = toYt(a, t);
    S.source.seek(yt);
    S.source.read = { ...S.source.read, yt, atMs: now };
  }

  /** The wall's timeline, from the cache or Soma; a 202 means Soma is still building it (polled each second, 15 min at most). */
  async function fetchTimeline(id, token) {
    const [key, sess] = id.split("|");
    const url = `/api/pitwall?key=${encodeURIComponent(key)}&session=${encodeURIComponent(sess)}`;
    for (let poll = 0; poll < 900; poll++) {
      // eslint-disable-next-line no-await-in-loop -- one request at a time: each asks whether the last build step is done
      const r = await getJson(url, 120000, LIMITS.bodyChars);
      if (token !== S.loading) return null;
      if (r.status === 202) {
        showBuilding(obj(r.body) ?? {});
        // eslint-disable-next-line no-await-in-loop -- the wait between polls
        await new Promise(res => setTimeout(res, 1000));
        continue;
      }
      if (!r.ok) throw new Error(str(r.body?.error) ?? `Soma answered ${r.status}.`);
      return validateTimeline(r.body);
    }
    throw new Error("Soma took more than 15 minutes to build this session: pick it again to keep waiting.");
  }

  function showBuilding(b) {
    const done = numOr(b.doneS, 0), of = numOr(b.ofS, 0), bar = $("pw-build");
    setStatus(`Soma is reading this session from its recording: ${Math.round(done / 60)}${of > 0 ? ` of ${Math.round(of / 60)}` : ""} minutes.`); // a lap race has no length to say
    bar.hidden = !(of > 0);
    bar.max = Math.max(1, of);
    bar.value = Math.min(done, bar.max);
  }

  async function loadTimeline(id) {
    const token = ++S.loading;
    S.tl = S.cache.get(id) ?? null;
    if (S.tl) { onTimeline(); return; }
    clearWall();
    setStatus("Loading the session…");
    try {
      const tl = await fetchTimeline(id, token);
      if (!tl || token !== S.loading) return;
      S.cache.delete(id);
      S.cache.set(id, tl);
      for (const k of [...S.cache.keys()].slice(0, Math.max(0, S.cache.size - 2))) S.cache.delete(k); // rule 3: two kept
      S.tl = tl;
      onTimeline();
    } catch (e) {
      if (token === S.loading) setStatus(`Not loaded: ${e.message}`, true);
    } finally {
      if (token === S.loading) $("pw-build").hidden = true;
    }
  }

  function onTimeline() {
    const tl = S.tl, b = tl.bad;
    S.drawn.clear();
    S.lastKey = "";
    drawStrip(tl);
    S.events = buildEvents(tl);
    drawEvents();
    S.inRecT = null;
    void drawMap(tl); // drawMap says in the panel when there's no map
    if (!linkedAnchor() && !(S.own.recT >= tl.startS && S.own.recT <= tl.endS)) setOwn(tl.greenS ?? tl.startS, performance.now(), { playing: false });
    const dropped = [b.frames ? `${b.frames} frames` : "", b.rows ? `${b.rows} car rows` : ""].filter(Boolean).join(" and ");
    setStatus(dropped ? `${tl.track}: ${dropped} were malformed and left out.` : `${tl.track} · ${tl.type}`, !!dropped);
    if (b.unsorted) console.warn("Pit wall: frames came out of order and were sorted");
  }

  function clearWall() {
    for (const id of ["p-stand", "p-fuel", "p-rel", "said-body", "ev-list", "tm-marks", "map-box"]) setHtml($(id), "");
    S.mapDots = new Map();
    S.inRecT = null;
    S.lastKey = "";
    S.events = [];
    S.evShown = [];
    S.evAt = -1;
  }

  // ---------- Choosing the session; following the video ----------

  const sessionId = (rec, s) => `${rec.key}|${s.num}`;
  /** Each session to pick; a recording with a video saved is marked ▶, a session linked to the video shown says so. */
  function pickerItems() {
    const linked = new Set(anchorsOf().map(a => a.id));
    const items = [];
    for (const rec of S.recordings) {
      const mark = rec.videos > 0 ? ` · ▶ ${rec.videos === 1 ? "video" : `${rec.videos} videos`}` : "";
      for (const s of rec.sessions) {
        const id = sessionId(rec, s);
        items.push({ value: id, title: `${rec.label} · ${s.label}`, detail: `${s.type}${mark}${linked.has(id) ? " · synced to this video" : ""}` });
      }
    }
    return items;
  }

  function selectSession(id, manual) {
    if (!id) return;
    if (manual) { S.follow = false; store(KEYS.follow, false); }
    if (id === S.pickId) { drawFollow(); return; }
    if (keyOf(id) !== keyOf(S.pickId)) void videosFor(keyOf(id)); // videosFor shows its own failures
    // Leaving a session: the own clock starts where the new one's point says, else at its green flag (onTimeline).
    S.pickId = id;
    store(KEYS.pick, id);
    S.picker.set(pickerItems(), id);
    drawFollow();
    void loadTimeline(id); // loadTimeline shows its own failures in the status line
  }

  function followVideo(now) {
    if (!S.follow || !S.video) return;
    const yt = videoNow(now), cur = linkedAnchor(), tl = S.tl;
    // A session shown without a sync point is being lined up: it stays (12-31, his: "for some reason it switches sessions": an
    // Unsync took the race's point away and the qualifying point, the only one left, took the wall there).
    if (S.pickId && !cur) return;
    if (cur && tl && num(yt) && toRec(cur, yt) >= tl.startS && toRec(cur, yt) <= tl.endS) return; // still inside the session shown
    const a = pickAnchor(anchorsOf(), yt);
    if (a && a.id !== S.pickId && S.recordings.some(r => r.sessions.some(s => sessionId(r, s) === a.id))) selectSession(a.id, false);
  }

  function drawFollow() {
    const btn = $("pw-follow"), has = anchorsOf().length > 0;
    btn.hidden = !has;
    btn.setAttribute("aria-pressed", String(S.follow));
  }

  async function loadSessions() {
    try {
      const r = await getJson("/api/pitwall/sessions", 10000, 4e6);
      if (!r.ok) throw new Error(str(r.body?.error) ?? `Soma answered ${r.status}.`);
      S.recordings = validateSessions(r.body);
    } catch (e) {
      setStatus(`No sessions: ${e.message} Is Soma running?`, true);
      return;
    }
    const items = pickerItems(), saved = str(loadStored(KEYS.pick, null));
    if (items.length === 0) { setStatus("No recordings with a session yet: race with Soma recording, then come back.", true); return; }
    const first = S.recordings[0], race = first.sessions.find(s => s.type === "Race") ?? first.sessions[0];
    const want = items.some(i => i.value === saved) ? saved : sessionId(first, race);
    S.picker.set(items, null);
    selectSession(want, false);
  }

  // ---------- The video: load, modes, the pop-out channel ----------

  async function startLocal(at, playing) {
    const id = videoId(), token = ++S.starting;
    stopSource();
    if (!id) return;
    try {
      const src = await makeLocalSource($("vid-host"), id, at);
      // A newer start, another video or another place since: this player isn't wanted (left alive, it would play on unseen).
      if (token !== S.starting || videoId() !== id || (S.mode !== "docked" && S.mode !== "pip")) { src.destroy(); return; }
      S.source = src;
      if (playing) waitThen(src, () => src.play());
    } catch (e) {
      setStatus(e.message, true);
    }
  }

  /** Runs fn once the player is ready (YouTube takes a moment), checking 25 times, 5 s at most. */
  function waitThen(src, fn) {
    let left = 25;
    const t = setInterval(() => {
      left--;
      if (src.ready) { clearInterval(t); fn(); } else if (left <= 0) clearInterval(t);
    }, 200);
  }

  function stopSource() {
    if (S.source?.kind === "local") S.source.destroy();
    S.source = null;
  }

  function remoteSource(v) {
    const post = m => S.channel.postMessage({ ...m, v });
    return {
      kind: "remote", id: v, ready: true, read: null, rates: [1], error: "",
      poll() { /* the pop-out sends its time; nothing to ask */ },
      seek: yt => post({ type: "seek", yt }), play: () => post({ type: "play" }), pause: () => post({ type: "pause" }),
      setRate: r => post({ type: "rate", r }), load: (id, yt) => S.channel.postMessage({ type: "load", v: id, yt }), destroy() { /* the window is its own */ },
    };
  }

  function onChannel(e) {
    const m = e.data;
    if (!obj(m) || parseVideoId(m.v ?? "") !== m.v) return;
    if (m.type === "closed") { if (S.mode === "popout") setMode("docked"); return; }
    if (m.type !== "time" || !num(m.yt) || !num(m.rate)) return;
    if (m.v !== videoId()) return; // a pop-out left open on another recording's video: it isn't this wall's clock
    if (S.mode !== "popout") adoptPopout(); // a pop-out left open from before a reload
    if (S.source?.kind !== "remote" || S.source.id !== m.v) S.source = remoteSource(m.v);
    S.source.read = steadyRead(S.source.read, { yt: m.yt, rate: m.rate, playing: m.playing === true, atMs: performance.now() });
    if (Array.isArray(m.rates)) S.source.rates = m.rates.filter(num).slice(0, 16);
  }

  function adoptPopout() {
    stopSource();
    S.mode = "popout";
    drawMode();
  }

  /** Switch the video's place. Docked and PiP are one player moved by CSS, so switching between them doesn't reload it. */
  function setMode(mode) {
    if (!MODES.includes(mode)) return;
    const was = S.mode, now = performance.now(), yt = videoNow(now), playing = !!S.source?.read?.playing;
    if (mode === "popout" && !openPopout(yt, playing)) return;
    if (was === "popout" && mode !== "popout") { S.popup?.close(); S.popup = null; }
    S.mode = mode;
    if (mode !== "popout") store(KEYS.mode, mode);
    drawMode();
    if (mode === "popout" || mode === "none") stopSource(); // the player here goes, or its sound plays on hidden
    if (mode === "popout") S.source = remoteSource(videoId());
    else if (mode !== "none" && S.source?.kind !== "local") void startLocal(yt, playing); // startLocal shows its own failures
  }

  /** Opens the pop-out where the video is (playing on if it was, when the browser lets it). */
  function openPopout(yt, playing) {
    if (!videoId()) { setStatus("Add this recording's video first, then pop it out.", true); return false; }
    const at = `${num(yt) ? `&t=${Math.floor(yt)}` : ""}${playing ? "&play=1" : ""}`;
    const w = window.open(`/pitwall-video.html?v=${videoId()}${at}`, "soma-pitwall-video", "popup,width=1280,height=760");
    if (!w) { setStatus("The browser blocked the pop-out: allow pop-ups for this page, then press Pop out again.", true); return false; }
    S.popup = w;
    return true;
  }

  function drawMode() {
    const shown = S.video ? S.mode : "none"; // no video loaded is "No video", whatever mode is saved
    document.body.dataset.mode = shown;
    // Syncing sits under the video; popped out, in the bar under the transport row; with no video there's nothing to sync.
    const bar = $("pw-syncbar");
    if (shown === "popout") $("pw-transport").after(bar); else $("vid-host").after(bar);
    bar.hidden = shown === "none";
    // Where the video plays goes with the video too (12-31, his: "these should be by the video panel too"); with no video, in the
    // top bar, so it can always be brought back.
    if (shown === "none") $("pw-vidmenu").after($("pw-modes")); else bar.append($("pw-modes"));
    for (const b of document.querySelectorAll("#pw-modes button")) b.setAttribute("aria-pressed", String(b.dataset.mode === shown));
    $("vid-pop").hidden = S.mode !== "pip";
    placePip();
    applyLayout();
  }

  /** Plays a video here or in the pop-out, from at (video seconds). A new player only when the video changes. */
  function playVideo(id, at) {
    if (S.mode === "popout" && S.source) { S.source.load(id, at); S.source = remoteSource(id); return; }
    if (S.mode !== "none") void startLocal(at, false); // startLocal shows its own failures
  }

  /** The video shown, or none: the player follows. show: he asked for it (pasted), so "No video" gives way to docked. */
  function showVideo(video, show = false) {
    const was = videoId();
    S.video = video;
    S.removeAtMs = 0;
    drawVideoBar();
    drawFollow();
    S.picker.set(pickerItems());
    if (!video) {
      if (S.mode === "popout") { S.popup?.close(); S.popup = null; S.mode = "docked"; }
      stopSource();
      drawMode();
      return;
    }
    if (show && S.mode === "none") { S.mode = "docked"; store(KEYS.mode, "docked"); }
    drawMode();
    if (video.id === was && S.source) return;
    const point = video.anchors.find(a => a.id === S.pickId);
    playVideo(video.id, point ? point.yt : 0); // where he linked this session, else the start
  }

  // ---------- His videos, saved in Soma: a recording's, pasted, added to another, removed ----------

  /** A recording's videos from Soma; the one shown stays if it covers this recording too (Follow video moving between
   *  recordings), else the recording's latest. */
  async function videosFor(key) {
    const token = ++S.videoLoads;
    try {
      const r = await getJson(`/api/pitwall/videos?key=${encodeURIComponent(key)}`, 10000, 2e6);
      if (!r.ok) throw new Error(str(r.body?.error) ?? `Soma answered ${r.status}.`);
      if (token !== S.videoLoads) return;
      S.keyVideos = validateVideos(r.body);
      setCount(key, S.keyVideos.length);
      const keep = S.video && S.keyVideos.some(v => v.id === S.video.id) ? S.video : null;
      showVideo(keep ?? S.keyVideos[0] ?? null);
    } catch (e) {
      if (token === S.videoLoads) setStatus(`This recording's videos didn't load: ${e.message}`, true);
    }
  }

  /** How many videos a recording has, for the picker's mark. */
  function setCount(key, n) {
    const rec = S.recordings.find(r => r.key === key);
    if (rec) rec.videos = Math.max(0, n);
  }
  const recLabel = key => S.recordings.find(r => r.key === key)?.label ?? key;

  /** Soma's answer for a video: it replaces the one shown and its place in the recording's list. */
  function tookVideo(raw) {
    const v = cleanVideo(raw);
    if (!v) throw new Error("Soma's answer isn't a video.");
    S.keyVideos = [v, ...S.keyVideos.filter(x => x.id !== v.id)].slice(0, LIMITS.videos);
    return v;
  }

  /** A pasted link is saved with the recording shown, and shown. */
  async function attachPasted(text) {
    const id = parseVideoId(text), key = keyOf(S.pickId);
    if (!id) { setStatus("That isn't a YouTube link: paste the address of the video (youtube.com/watch?v=… or youtu.be/…).", true); return; }
    if (!key) { setStatus("Pick a recording first: the video is saved with it.", true); return; }
    try {
      const raw = await sendJson("/api/pitwall/video", { key, id });
      if (keyOf(S.pickId) !== key) return; // he moved on: it's saved, the other recording shows its own
      const v = tookVideo(raw);
      setCount(key, S.keyVideos.length);
      showVideo(v, true);
      setStatus(`Video saved with ${recLabel(key)}: picking this recording loads it.`);
    } catch (e) {
      setStatus(`Video not saved: ${e.message}`, true);
    }
  }

  /** The video shown, added to another recording (a stream with practice from one and the race from another). */
  async function addToRecording(key) {
    const v = S.video;
    S.addPicker.set(addItems(), null);
    S.addPicker.box.value = ""; // the picker keeps a focused box's text; this one is an action, not a choice
    if (!v || !key) return;
    try {
      const was = v.recordings.includes(key), saved = cleanVideo(await sendJson("/api/pitwall/video", { key, id: v.id }));
      if (!saved) throw new Error("Soma's answer isn't a video.");
      const rec = S.recordings.find(r => r.key === key);
      if (rec && !was) rec.videos++;
      if (videoId() === saved.id) { S.video = { ...S.video, recordings: saved.recordings }; drawVideoBar(); S.picker.set(pickerItems()); }
      setStatus(`This video is on ${recLabel(key)} too: pick its session, line it up and Sync.`);
    } catch (e) {
      setStatus(`Not added: ${e.message}`, true);
    }
  }

  /** Another of this recording's videos (it becomes the latest). */
  async function chooseVideo(id) {
    const key = keyOf(S.pickId), v = S.keyVideos.find(x => x.id === id);
    if (!v || !key) return;
    try {
      const raw = await sendJson("/api/pitwall/video", { key, id });
      if (keyOf(S.pickId) === key) showVideo(tookVideo(raw));
    } catch (e) {
      setStatus(`Not switched: ${e.message}`, true);
    }
  }

  /** Remove was pressed once, within the last 5 s. */
  const asking = now => S.removeAtMs > 0 && now - S.removeAtMs < 5000;

  /** Takes the video off this recording, with its points here; the first press asks, a second within 5 s removes. */
  async function removeFromRecording() {
    const v = S.video, key = keyOf(S.pickId), now = performance.now();
    if (!v || !key) return;
    if (!asking(now)) { S.removeAtMs = now; drawVideoBar(); setTimeout(drawVideoBar, 5100); return; }
    S.removeAtMs = 0;
    try {
      await sendJson("/api/pitwall/video/detach", { key, id: v.id });
      S.keyVideos = S.keyVideos.filter(x => x.id !== v.id);
      setCount(key, S.keyVideos.length);
      if (keyOf(S.pickId) === key) showVideo(S.keyVideos[0] ?? null);
      setStatus(`Video removed from ${recLabel(key)}, with its sync points there. Paste it again to put it back.`);
    } catch (e) {
      setStatus(`Not removed: ${e.message}`, true);
      drawVideoBar();
    }
  }

  /** The recordings the video shown could be added to: the ones it doesn't cover. */
  function addItems() {
    const on = new Set(S.video?.recordings ?? []);
    return S.recordings.filter(r => !on.has(r.key)).map(r => ({ value: r.key, title: r.label, detail: r.sessions.map(x => x.label).join(", ") }));
  }

  function drawVideoBar() {
    const v = S.video, key = keyOf(S.pickId), others = v ? v.recordings.filter(k => k !== key) : [];
    $("pw-url").value = v ? `https://www.youtube.com/watch?v=${v.id}` : "";
    $("pw-vids").hidden = !v;
    // The link menu opens itself while the recording has no video, and folds away once one is saved.
    const menu = $("pw-vidmenu");
    if (!v) menu.open = true; else if (!S.hadVideo) menu.open = false;
    S.hadVideo = !!v;
    setText(menu.querySelector("summary"), v ? "Video link ▾" : "Add the video ▾");
    $("pw-vid-pick").hidden = S.keyVideos.length < 2;
    S.vidPicker.set(S.keyVideos.map((x, i) => ({ value: x.id, title: `youtu.be/${x.id}`, detail: i === 0 ? "the latest" : "" })), v?.id ?? null);
    S.addPicker.set(addItems(), null);
    setText($("pw-vid-also"), others.length ? `Also on ${others.map(recLabel).join(", ")}` : "");
    $("pw-vid-also").hidden = others.length === 0;
    const ask = asking(performance.now());
    setText($("pw-vid-remove"), ask ? "Press again to remove" : "Remove from this recording");
    $("pw-vid-remove").classList.toggle("warn", ask);
  }

  /** One session's point, shown at once and saved in Soma (null clears it). A failed save says so and reloads Soma's copy. */
  async function writeAnchor(id, point) {
    const where = splitAnchorId(id), v = S.video;
    if (!where || !v) return;
    S.video = withAnchor(v, id, point);
    S.picker.set(pickerItems());
    drawFollow();
    const token = ++S.writes;
    try {
      const raw = await sendJson("/api/pitwall/anchor", { id: v.id, key: where.key, session: where.session, yt: point?.yt ?? null, rec: point?.rec ?? null });
      const saved = cleanVideo(raw);
      if (token === S.writes && saved && videoId() === saved.id) S.video = saved;
    } catch (e) {
      setStatus(`Sync not saved: ${e.message}`, true);
      if (token === S.writes) void videosFor(keyOf(S.pickId)); // Soma's copy back; videosFor shows its own failures
    }
  }

  /** Once: the points this browser kept before Soma did are sent to Soma, then dropped here. Kept if Soma didn't answer, to try
   *  again next time; one Soma refuses (400) never will be saved, so it doesn't hold the rest back. */
  async function migrateAnchors() {
    const raw = loadStored(OLD.anchors, null);
    if (raw === null) { localStorage.removeItem(OLD.video); return; }
    const asks = migrationAsks(raw);
    let failed = 0;
    for (const a of asks) {
      try {
        // eslint-disable-next-line no-await-in-loop -- one at a time: each point is a write of Soma's file
        await sendJson("/api/pitwall/anchor", a);
      } catch (e) {
        if (e.status !== 400) failed++;
        console.warn(`Pit wall: the browser's sync point ${a.key}|${a.session} not moved into Soma`, e);
      }
    }
    if (failed > 0) { setStatus(`${failed} of the sync points this browser kept didn't reach Soma: they stay here and are sent next time.`, true); return; }
    localStorage.removeItem(OLD.anchors);
    localStorage.removeItem(OLD.video);
    if (asks.length) setStatus(`Moved ${asks.length} sync point${asks.length === 1 ? "" : "s"} from this browser into Soma: each recording now loads its own video.`);
  }

  // ---------- Picture-in-picture: drag and resize, remembered ----------

  function pipBox() {
    const saved = obj(loadStored(KEYS.pip, null)) ?? {};
    const w = numOr(saved.w, 480);
    // First time: bottom left, over conditions and what was said, clear of the standings and the strip.
    return clampBox({ w, x: numOr(saved.x, 16), y: numOr(saved.y, innerHeight - pipHeight(w) - 90) });
  }
  function placePip(box) {
    const el = $("vid");
    if (S.mode !== "pip") { el.style.removeProperty("left"); el.style.removeProperty("top"); el.style.removeProperty("width"); return; }
    const b = box ?? pipBox();
    el.style.left = `${b.x}px`;
    el.style.top = `${b.y}px`;
    el.style.width = `${b.w}px`;
  }

  /** Pointer drag on a handle: move(dx, dy, start) while held, saved on release. The iframe ignores the pointer meanwhile. */
  function dragWith(handle, move) {
    handle.addEventListener("pointerdown", e => {
      if (S.mode !== "pip" || e.button !== 0 || e.target.closest("button")) return;
      e.preventDefault();
      const start = pipBox(), x0 = e.clientX, y0 = e.clientY;
      handle.setPointerCapture(e.pointerId);
      document.body.classList.add("moving");
      const onMove = ev => placePip(move(ev.clientX - x0, ev.clientY - y0, start));
      const onUp = ev => {
        handle.removeEventListener("pointermove", onMove);
        handle.removeEventListener("pointerup", onUp);
        handle.removeEventListener("pointercancel", onUp);
        document.body.classList.remove("moving");
        store(KEYS.pip, move(ev.clientX - x0, ev.clientY - y0, start));
      };
      handle.addEventListener("pointermove", onMove);
      handle.addEventListener("pointerup", onUp);
      handle.addEventListener("pointercancel", onUp);
    });
  }

  /** The floating video's height at width w: its drag bar, the video, and the sync bar under it (the video's buttons in it, 12-31),
   *  so none of it is clamped off the bottom of the window. */
  function pipHeight(w) {
    const bar = $("pw-syncbar"), under = $("vid").contains(bar) && !bar.hidden ? bar.offsetHeight : 0;
    return w * 9 / 16 + 32 + under;
  }

  function clampBox(b) {
    const w = Math.min(Math.max(b.w, 240), Math.max(240, innerWidth - 16)), h = pipHeight(w);
    return { w, x: Math.min(Math.max(b.x, 0), Math.max(0, innerWidth - w)), y: Math.min(Math.max(b.y, 0), Math.max(0, innerHeight - h)) };
  }

  // Keyboard: arrows move the box, + and - size it (2.1.1).
  function pipKeys(e) {
    if (S.mode !== "pip") return;
    const step = e.shiftKey ? 60 : 20, b = pipBox();
    const moves = { ArrowLeft: [-step, 0, 0], ArrowRight: [step, 0, 0], ArrowUp: [0, -step, 0], ArrowDown: [0, step, 0], "+": [0, 0, 40], "=": [0, 0, 40], "-": [0, 0, -40] };
    const m = moves[e.key];
    if (!m) return;
    e.preventDefault();
    const next = clampBox({ x: b.x + m[0], y: b.y + m[1], w: b.w + m[2] });
    store(KEYS.pip, next);
    placePip(next);
  }

  function wirePip() {
    dragWith($("vid-bar"), (dx, dy, s) => clampBox({ x: s.x + dx, y: s.y + dy, w: s.w }));
    dragWith($("vid-size"), (dx, _dy, s) => clampBox({ x: s.x, y: s.y, w: s.w + dx }));
    $("vid-bar").addEventListener("keydown", pipKeys);
    addEventListener("resize", () => placePip());
  }

  // ---------- Drawing the wall ----------

  const meta = (tl, idx) => tl.carMap.get(idx) ?? { idx, number: String(idx), short: `#${idx}`, classId: -1, startPos: null };
  const classOf = (tl, id) => tl.classMap.get(id) ?? { id, name: "", color: "#9aa7b3" };
  function inkOn(hex) {
    const h = hex.length === 4 ? hex.replace(/[0-9a-f]/gi, c => c + c).slice(1) : hex.slice(1);
    const [r, g, b] = [0, 2, 4].map(i => parseInt(h.slice(i, i + 2), 16));
    return 0.299 * r + 0.587 * g + 0.114 * b > 140 ? "#000" : "#fff";
  }
  const chip = (tl, classId, text) => { const c = classOf(tl, classId); return `<span class="pos" style="--c:${c.color};--t:${inkOn(c.color)}">${esc(text)}</span>`; };
  const dist = r => num(r[C.LAPS]) && num(r[C.PCT]) ? r[C.LAPS] + r[C.PCT] : null;
  const STATE_MARK = { [STATE.PIT_ROAD]: ["PIT", "pit"], [STATE.STALL]: ["PIT", "pit"], [STATE.OFF]: ["OFF", "off"], [STATE.GONE]: ["OUT", "out"] };

  /** Gap to him in the standings: whole laps when a lap or more apart in race distance, else the race gap in seconds (Soma's
   *  raceGapS, the gap calls' own); the road gap only when Soma has no race gap. */
  function gapText(row, mine) {
    if (!mine || row === mine) return DASH;
    const a = dist(row), b = dist(mine);
    if (num(a) && num(b) && Math.abs(a - b) >= 1) return `${a > b ? "+" : "−"}${Math.floor(Math.abs(a - b))}L`;
    return signed(num(row[C.RACE_GAP]) ? row[C.RACE_GAP] : row[C.GAP], 1);
  }

  /** Their pace against his: typical lap against typical, else last against last; + = they're slower. */
  function vsYou(row, mine) {
    if (!mine) return { text: DASH, cls: "" };
    if (row === mine) return { text: "YOU", cls: "you" };
    const both = i => num(row[i]) && row[i] > 0 && num(mine[i]) && mine[i] > 0;
    const i = both(C.TYPICAL) ? C.TYPICAL : both(C.LAST) ? C.LAST : -1;
    if (i < 0) return { text: DASH, cls: "" };
    const d = row[i] - mine[i];
    return { text: signed(d, 2), cls: d >= 0 ? "slower" : "faster" };
  }

  /** Soma's stop: the lap it predicts next (? when unsure); after a stop, what it said just before → the lap it happened. */
  function somaCell(tl, idx, preds, recT) {
    const p = preds.get(idx);
    const next = p ? `L${p[1]}${p[2] === 1 ? "" : "?"}` : "";
    const list = tl.stopsByCar.get(idx) ?? [];
    const k = indexAtOrBefore(list, recT), done = k >= 0 ? list[k] : null;
    let was = "";
    if (done && int(done.lap)) {
      const off = int(done.predLap) ? Math.abs(done.lap - done.predLap) : null;
      const cls = off === null ? "" : off === 0 ? "hit" : off === 1 ? "near" : "miss";
      was = `<span class="${cls}">${int(done.predLap) ? `L${done.predLap}` : "?"} → L${done.lap}</span>`;
    }
    return [was, next ? `<span>${next}</span>` : ""].filter(Boolean).join(" ") || DASH;
  }

  function classGroups(tl, frame) {
    const groups = new Map();
    for (const r of frame.cars) {
      const c = meta(tl, r[C.IDX]).classId;
      if (!groups.has(c)) groups.set(c, []);
      groups.get(c).push(r);
    }
    const mine = meta(tl, tl.me).classId, order = [...groups.keys()].sort((a, b) => (b === mine) - (a === mine) || a - b);
    const posKey = r => num(r[C.CLASS_POS]) && r[C.CLASS_POS] > 0 ? r[C.CLASS_POS] : 999;
    return order.map(id => ({ id, rows: groups.get(id).sort((a, b) => posKey(a) - posKey(b)) }));
  }

  /** The car's maker, left of its name: its mark, an empty box of the same width when some cars in the session have one (the names
   *  stay in line), nothing when none do (a spec series). makes.js missing leaves the names as they were. */
  function makeOf(tl, m) {
    const M = typeof window === "object" ? window.SomaMakes : null;
    if (!M) return "";
    if (tl.anyMake === undefined) tl.anyMake = [...tl.carMap.values()].some(c => M.makerOf(c.model));
    return M.markOf(m.model, esc) || (tl.anyMake ? '<span class="make-none"></span>' : "");
  }

  function standingRow(tl, r, ctx) {
    const m = meta(tl, r[C.IDX]), me = r[C.IDX] === tl.me, vs = vsYou(r, ctx.mine);
    const moved = num(m.startPos) && num(r[C.POS]) && r[C.POS] > 0 ? m.startPos - r[C.POS] : null;
    const mv = moved === null ? DASH : moved > 0 ? `<span class="up">▲ ${moved}</span>` : moved < 0 ? `<span class="down">▼ ${-moved}</span>` : DASH;
    const mark = STATE_MARK[r[C.STATE]];
    const best = num(r[C.BEST]) && r[C.BEST] > 0 && r[C.BEST] === ctx.fastest ? `<span class="purple">${lapTime(r[C.BEST])}</span>` : lapTime(r[C.BEST]);
    return `<tr${me ? ' class="me"' : ""}><td>${chip(tl, m.classId, num(r[C.CLASS_POS]) && r[C.CLASS_POS] > 0 ? r[C.CLASS_POS] : DASH)}</td><td class="mv">${mv}</td>`
      + `<td class="no">${esc(m.number)}</td><td class="nm" title="${esc(m.name)}">${makeOf(tl, m)}${esc(m.short)}</td><td class="mk">${mark ? `<span class="mark ${mark[1]}">${mark[0]}</span>` : ""}</td>`
      + `<td>${gapText(r, ctx.mine)}</td><td>${lapTime(r[C.LAST])}</td><td class="vs ${vs.cls}">${vs.text}</td><td>${best}</td>`
      + `<td>${num(r[C.STOPS]) ? r[C.STOPS] : DASH}</td><td class="soma">${somaCell(tl, r[C.IDX], ctx.preds, ctx.recT)}</td></tr>`;
  }

  const STAND_HEAD = `<thead><tr><th>Pos</th><th>+/-</th><th>No.</th><th>Driver</th><th><span class="vh">Pit or off</span></th><th>Gap</th><th>Last lap</th><th>Vs you</th><th>Best</th>`
    + `<th title="Stops made">Stops</th><th title="Soma's predicted stop lap (? = not sure). After a stop: what Soma predicted just before it → the lap it happened, green on the right lap, amber one lap off, red two or more, ? no guess">Soma: stop</th></tr></thead>`;

  function standingsHtml(tl, frame, recT) {
    const mine = frame.cars.find(r => r[C.IDX] === tl.me) ?? null;
    const preds = new Map(frame.predicted.map(p => [p[0], p]));
    const body = classGroups(tl, frame).map(g => {
      const bests = g.rows.map(r => r[C.BEST]).filter(v => num(v) && v > 0);
      const ctx = { mine, preds, recT, fastest: bests.length ? Math.min(...bests) : null };
      const c = classOf(tl, g.id);
      return `<tbody><tr class="cls" style="--c:${c.color}"><th colspan="11"><span>${esc(c.name)}</span> <small>${g.rows.length} cars</small></th></tr>`
        + `${g.rows.map(r => standingRow(tl, r, ctx)).join("")}</tbody>`;
    }).join("");
    return `<table class="stand">${STAND_HEAD}${body}</table>${summaryHtml(tl, frame, mine)}`;
  }

  function summaryHtml(tl, frame, mine) {
    const c = classOf(tl, meta(tl, tl.me).classId), inClass = frame.cars.filter(r => meta(tl, r[C.IDX]).classId === c.id).length;
    const pos = mine && num(mine[C.CLASS_POS]) && mine[C.CLASS_POS] > 0 ? `P${mine[C.CLASS_POS]}` : DASH;
    const lap = num(frame.me?.lap) ? frame.me.lap : DASH;
    return `<div class="sum"><span>${esc(c.name)} <b>${pos}</b><small>/${inClass}</small></span><span>Lap <b>${lap}</b>`
      + `${num(frame.lapsLeft) ? `<small> · ${frame.lapsLeft} to go</small>` : ""}</span><span>Time left <b>${clockText(frame.timeLeftS)}</b></span></div>`;
  }

  /** The relative: cars nearest on the road by gap, 5 ahead and 5 behind, him in the middle. */
  function relativeHtml(tl, frame) {
    const mine = frame.cars.find(r => r[C.IDX] === tl.me);
    const near = frame.cars.filter(r => r[C.IDX] !== tl.me && r[C.STATE] !== STATE.GONE && num(r[C.GAP]));
    const ahead = near.filter(r => r[C.GAP] > 0).sort((a, b) => a[C.GAP] - b[C.GAP]).slice(0, 5).reverse();
    const behind = near.filter(r => r[C.GAP] <= 0).sort((a, b) => b[C.GAP] - a[C.GAP]).slice(0, 5);
    const row = r => {
      const m = meta(tl, r[C.IDX]), me = r === mine, a = dist(r), b = mine ? dist(mine) : null;
      const laps = !me && num(a) && num(b) ? (a - b > 0.5 ? ["ahead", "+1L"] : a - b < -0.5 ? ["down", "−1L"] : null) : null;
      const pos = num(r[C.CLASS_POS]) && r[C.CLASS_POS] > 0 ? r[C.CLASS_POS] : DASH;
      return `<tr class="${me ? "me" : laps ? laps[0] : ""}"><td>${chip(tl, m.classId, pos)}</td><td class="no">${esc(m.number)}</td>`
        + `<td class="nm">${makeOf(tl, m)}${esc(m.short)}${laps ? ` <small>${laps[1]}</small>` : ""}</td><td class="gap">${me ? "0.0" : signed(r[C.GAP], 1)}</td></tr>`;
    };
    const rows = [...ahead, ...(mine ? [mine] : []), ...behind];
    return `<h2>Relative <small><span class="ahead">Lap ahead</span> <span class="down">Lap down</span></small></h2>`
      + `<table class="rel">${rows.map(row).join("") || `<tr><td>${DASH}</td></tr>`}</table>` + predictedHtml(tl, frame, mine);
  }

  /** His predicted lap under the relative (12-31, his: "there's some white space around here"): to the tenth, as the wall's frames
   *  are a second apart; the gap to his best clean lap so far at this point of the track, green when he's up on it. */
  function predictedHtml(tl, frame, mine) {
    const r = mine && num(mine[C.PCT]) ? predictAt(tl.myLaps, frame.t, mine[C.PCT]) : null;
    const tenths = v => (v >= 60 ? `${Math.floor(v / 60)}:${(v % 60).toFixed(1).padStart(4, "0")}` : v.toFixed(1));
    const head = `<span class="lbl">Predicted lap${num(r?.lap) ? ` ${r.lap}` : ""}</span>`;
    if (!r || !num(r.predicted)) return `<div class="pred">${head}<b>${DASH}</b>${r?.why ? `<small>${esc(r.why)}</small>` : ""}</div>`;
    const cls = r.delta < 0 ? "ok" : r.delta > 0 ? "bad" : "";
    return `<div class="pred">${head}<b>${tenths(r.predicted)}</b><span class="d ${cls}">${signed(r.delta, 2)}</span>`
      + `<small>vs best ${lapTime(r.best)}, lap ${r.bestLap}</small></div>`;
  }

  const tile = (label, value, cls = "") => `<div class="tile ${cls}"><span>${label}</span><b>${value}</b></div>`;
  /** A number Soma doesn't have yet says why, small (12-30: a big dash read as a shrinking bar). */
  const why = text => `<small class="why">${esc(text)}</small>`;

  /** Why a fuel number is missing: his burn needs laps of his (2 clean ones, or races.db's); the plan and window are races'. */
  function fuelWhy(tl) { return tl.type === "Race" ? "after 2 clean laps" : "races only"; }

  function fuelBarHtml(frame) {
    const m = frame.me ?? {}, b = fuelBarParts(frame.lapsLeft, m.lapsOfFuel, m.lap, obj(m.plan)?.nextStopLap);
    if (!b) return "";
    const says = b.short > 0 ? `${b.short.toFixed(1)} laps short` : `${(-b.short).toFixed(1)} laps spare`;
    // Fuel past the race's outline is spare, green like the words under it (01-01, his screenshot: blue spilling out of the box).
    const inside = Math.min(b.fuel, b.race), spare = b.fuel - inside;
    return `<div class="fuelbar" title="Outline: laps left in the race. Fill: your laps of fuel, green past the outline where it's spare. Tick: the plan's next stop.">`
      + `<i class="race" style="width:${b.race.toFixed(1)}%"></i><i class="fuel ${b.short > 0 ? "short" : "ok"}" style="width:calc(${inside.toFixed(1)}% - 8px)"></i>`
      + `${spare > 0.05 ? `<i class="spare" style="left:${inside.toFixed(1)}%;width:${spare.toFixed(1)}%"></i>` : ""}`
      + `${num(b.tick) ? `<i class="tick" style="left:${b.tick.toFixed(1)}%"></i>` : ""}</div>`
      + `<p class="fuelbar-says">${m.lapsOfFuel.toFixed(1)} laps of fuel · ${Math.round(frame.lapsLeft)} to go · <b class="${b.short > 0 ? "bad" : "ok"}">${says}</b></p>`;
  }

  function fuelHtml(tl, frame) {
    const m = frame.me ?? {}, plan = obj(m.plan), win = obj(m.window), w = fuelWhy(tl);
    const opens = win && num(win.openLap) && num(win.closeLap) ? `${win.openLap}–${win.closeLap}` : why(w);
    const planRows = plan
      ? `<dt>Plan</dt><dd>${esc(plan.name ?? DASH)}</dd><dt>Next stop</dt><dd>${num(plan.nextStopLap) ? `Lap ${plan.nextStopLap}` : DASH}</dd>`
        + `<dt>Fill</dt><dd>${num(plan.fillL) ? `${plan.fillL.toFixed(1)} L` : DASH}</dd><dt>Tyres</dt><dd>${esc(plan.tyres ?? DASH)}</dd>`
      : `<dt>Plan</dt><dd>${why(tl.type === "Race" ? "none saved for this race" : "races only")}</dd>`;
    return `<h2>Pit stop and fuel <small>what Soma thinks</small></h2>`
      + `<div class="tiles big">${tile("Pit window", opens, "blue")}${tile("Fuel laps left", num(m.lapsOfFuel) ? m.lapsOfFuel.toFixed(1) : why(w))}</div>`
      + fuelBarHtml(frame)
      + `<div class="tiles">${tile("Fuel", num(m.fuelL) ? `${m.fuelL.toFixed(1)} L` : DASH)}${tile("Per lap", num(m.burnL) ? `${m.burnL.toFixed(2)} L` : why(w))}`
      + `${tile("Spare laps", num(m.spareLaps) ? signed(m.spareLaps, 1) : why(w), num(m.spareLaps) ? (m.spareLaps >= 0 ? "ok" : "bad") : "")}`
      + `${tile("Fuel time left", num(m.fuelTimeS) ? clockText(m.fuelTimeS) : why(w))}</div>`
      + `<dl class="plan">${planRows}</dl>${str(m.stint) ? `<p class="stint">${esc(m.stint)}</p>` : ""}${condLine(tl, frame)}`;
  }

  const WET = ["Unknown", "Dry", "Mostly dry", "Very lightly wet", "Lightly wet", "Moderately wet", "Very wet", "Extremely wet"];
  /** Conditions in one line, his incidents and iRating beside them (12-30, his: "conditions panel doesn't need to be that big"). */
  function condLine(tl, frame) {
    const w = frame.weather ?? {}, m = frame.me ?? {}, car = meta(tl, tl.me);
    const wet = int(w.wetness) && w.wetness > 0 && w.wetness < WET.length ? WET[w.wetness] : null;
    const bits = [wet, num(w.trackC) ? `track ${w.trackC.toFixed(1)}°C` : null, num(w.airC) ? `air ${w.airC.toFixed(1)}°C` : null,
      num(w.precip) ? (w.precip > 0 ? `rain ${Math.round(w.precip * 100)}%` : "no rain") : null].filter(Boolean);
    const ir = num(m.irDelta) ? ` · <b class="${m.irDelta >= 0 ? "ok" : "bad"}">iR ${signed(m.irDelta, 0)}</b>${num(car.irating) ? ` <small>from ${car.irating.toLocaleString()}</small>` : ""}` : "";
    const flag = m.carFlag === "black" ? ` · <b class="bad">Black flag</b>` : m.carFlag === "meatball" ? ` · <b class="warn">Meatball</b>` : "";
    return `<p class="cond${w.wetness > 1 ? " is-wet" : ""}">${esc(bits.join(" · ")) || DASH}</p>`
      + `<p class="cond-me"><b class="inc">${num(m.incidents) ? `${m.incidents}x` : DASH}</b>${ir}${flag}</p>`;
  }

  function saidHtml(tl, recT) {
    const k = indexAtOrBefore(tl.calls, recT);
    const last = k >= 0 ? tl.calls.slice(Math.max(0, k - 7), k + 1).reverse() : [];
    const at = t => clockText(t - (tl.greenS ?? tl.startS));
    const li = (c, i) => `<li class="${c.who}${i === 0 && recT - c.t < 5 ? " now" : ""}"><span class="who">${c.who === "spotter" ? "Spotter" : "Engineer"}</span>`
      + `<time>${at(c.t)}</time><span class="txt">${esc(c.text)}</span></li>`;
    return `<ol class="said">${last.map(li).join("") || `<li class="none">Nothing said yet.</li>`}</ol>`;
  }

  function renderWall(recT) {
    const tl = S.tl, i = Math.max(0, indexAtOrBefore(tl.frames, recT)), frame = tl.frames[i];
    const k = indexAtOrBefore(tl.calls, recT), fresh = k >= 0 && recT - tl.calls[k].t < 5;
    const key = `${i}|${k}|${fresh}`;
    drawCursor(tl, recT);
    if (key === S.lastKey) return;
    S.lastKey = key;
    setHtml($("p-stand"), standingsHtml(tl, frame, recT));
    setHtml($("p-fuel"), fuelHtml(tl, frame));
    setHtml($("p-rel"), relativeHtml(tl, frame));
    setHtml($("said-body"), saidHtml(tl, recT));
  }

  // ---------- Inputs and the track map: drawn up to 30 times a second while the clock moves (12-30) ----------

  const TRACE_S = 8, DRAW_MS = 33;
  const INK = Object.freeze({ thr: "#3fd07a", brk: "#ff5a5a", abs: "#ffd23f", grid: "rgba(255,255,255,.08)" });

  /** The canvas at its shown size in device pixels; its 2-D context, or null while it has no size. */
  function sizedCanvas(cv) {
    const dpr = window.devicePixelRatio || 1, w = Math.round(cv.clientWidth * dpr), h = Math.round(cv.clientHeight * dpr);
    if (w < 2 || h < 2) return null;
    if (cv.width !== w || cv.height !== h) { cv.width = w; cv.height = h; }
    return cv.getContext("2d");
  }

  /** The last 8 s of throttle and brake, ABS marked on the brake line. Drawn at the samples' own times and slid with the clock
   *  (12-31, his: "the inputs graph is jittery": points read between the tenths at the clock's phase changed the trace's shape
   *  every draw), the right edge at the clock's moment. */
  function drawTrace(inp, recT) {
    const cv = $("in-trace"), ctx = sizedCanvas(cv);
    if (!ctx) return;
    const W = cv.width, H = cv.height, y = v => H - (v / 100) * (H - 4) - 2, left = recT - TRACE_S, x = t => ((t - left) / TRACE_S) * W;
    const i0 = Math.max(0, Math.ceil((left - inp.t0) / inp.step)), i1 = Math.min(inp.n - 1, Math.floor((recT - inp.t0) / inp.step));
    ctx.clearRect(0, 0, W, H);
    ctx.fillStyle = INK.grid;
    for (const q of [0.25, 0.5, 0.75]) ctx.fillRect(0, Math.round(H * q), W, 1);
    ctx.lineWidth = Math.max(1.5, W / 400);
    const edge = inputAt(inp, recT);
    for (const [key, ink] of [["throttle", INK.thr], ["brake", INK.brk]]) {
      ctx.strokeStyle = ink;
      ctx.beginPath();
      let pen = false;
      for (let i = i0; i <= i1; i++) {
        const v = inp[key][i], px = x(inp.t0 + i * inp.step);
        if (!num(v)) { pen = false; continue; }
        if (pen) ctx.lineTo(px, y(v)); else ctx.moveTo(px, y(v));
        pen = true;
      }
      if (pen && num(edge?.[key])) ctx.lineTo(W, y(edge[key]));
      ctx.stroke();
    }
    ctx.fillStyle = INK.abs;
    for (let i = i0; i <= i1; i++) {
      if (inp.abs[i] === 1 && num(inp.brake[i])) ctx.fillRect(x(inp.t0 + i * inp.step) - 1, y(inp.brake[i]) - 3, 3, 6);
    }
  }

  /** The pedals' bars, the wheel turned by his steering (+ = left), his gear and speed now. */
  function drawNow(inp, recT) {
    const at = inputAt(inp, recT);
    $("in-thr").style.height = `${num(at?.throttle) ? at.throttle : 0}%`;
    $("in-brk").style.height = `${num(at?.brake) ? at.brake : 0}%`;
    $("in-brk").classList.toggle("abs", !!at?.abs);
    const steer = num(at?.steer) ? at.steer : 0;
    $("in-wheel").style.transform = `rotate(${(-steer).toFixed(1)}deg)`;
    setText($("in-steer"), num(at?.steer) ? `${Math.round(Math.abs(steer))}°${Math.abs(steer) >= 1 ? (steer > 0 ? " L" : " R") : ""}` : DASH);
    setText($("in-gear"), gearText(at?.gear));
    setText($("in-kph"), num(at?.kph) ? `${Math.round(at.kph)} km/h` : DASH);
  }

  function setText(el, text) { if (el.textContent !== text) el.textContent = text; }

  function drawInputs(recT) {
    const inp = S.tl?.inputs;
    $("in-why").hidden = !!inp;
    if (!inp) return;
    drawTrace(inp, recT);
    drawNow(inp, recT);
  }

  /** The track's map from Soma (the Track tab's, traced from a clean lap), kept for the last few tracks; null when there's none. */
  async function mapOf(trackId) {
    if (!int(trackId)) return null;
    if (S.maps.has(trackId)) return S.maps.get(trackId);
    let map = null;
    try {
      const r = await getJson(`/api/trackmap?id=${trackId}`, 10000, 4e6);
      map = r.ok && obj(r.body) && mapFrame(r.body.points) ? { ...r.body, turns: await turnsOf(trackId) } : null;
    } catch (e) {
      console.warn("Pit wall: no track map", e); // the panel says there's none
    }
    if (S.maps.size >= LIMITS.maps) S.maps.delete(S.maps.keys().next().value);
    S.maps.set(trackId, map);
    return map;
  }

  /** The track's turns as the other maps number them (12-31, his: "consistent with the other track maps in the app"): his edited
   *  list from the Track tab, else Soma's picks; shares of the lap, capped. None when Soma has none or can't say. */
  async function turnsOf(trackId) {
    try {
      const r = await getJson(`/api/turns?id=${trackId}`, 10000, 1e5), b = obj(r.body);
      const list = r.ok && b ? (Array.isArray(b.saved) ? b.saved : b.auto) : null;
      return Array.isArray(list) ? list.filter(t => num(t) && t >= 0 && t < 1).slice(0, LIMITS.turns) : [];
    } catch (e) {
      console.warn("Pit wall: no turn numbers", e); // the map is drawn without them
      return [];
    }
  }

  /** The track drawn once per session, a dot per car (his on top); the dots move in drawMapDots. */
  async function drawMap(tl) {
    const map = await mapOf(tl.trackId), box = $("map-box");
    if (S.tl !== tl) return;
    S.mapDots = new Map();
    S.mapPts = null;
    if (!map) { setHtml(box, `<p class="why">No map of this track yet: Soma traces one from a clean lap.</p>`); return; }
    const f = mapFrame(map.points), pts = map.points, r = Math.max(f.w, f.h) / 70;
    const path = pts.map((p, i) => `${i ? "L" : "M"}${p[0].toFixed(1)} ${p[1].toFixed(1)}`).join("") + "Z";
    // Numbered as the Debrief's map: each on the road at its share of the lap, under the cars; a quarter bigger (his, 12-31: "up the
    // font a click or two": the wall's map is a small panel).
    const tsize = (Math.max(f.w, f.h) / 90) * 3;
    const turns = (map.turns ?? []).map((t, k) => { const p = pts[Math.round(t * pts.length) % pts.length];
      return `<text class="turn" x="${p[0].toFixed(1)}" y="${p[1].toFixed(1)}" font-size="${tsize.toFixed(1)}">${k + 1}</text>`; }).join("");
    const cars = [...tl.carMap.values()].sort((a, b) => (a.idx === tl.me) - (b.idx === tl.me));
    const dots = cars.map(c => `<circle data-i="${c.idx}" r="${(c.idx === tl.me ? r * 1.5 : r).toFixed(1)}" class="dot${c.idx === tl.me ? " me" : ""}" style="--c:${classOf(tl, c.classId).color}" visibility="hidden"><title>#${esc(c.number)} ${esc(c.short)}</title></circle>`).join("");
    setHtml(box, `<svg id="map-svg" viewBox="${(f.x0 - f.pad).toFixed(1)} ${(f.y0 - f.pad).toFixed(1)} ${(f.w + 2 * f.pad).toFixed(1)} ${(f.h + 2 * f.pad).toFixed(1)}" `
      + `preserveAspectRatio="xMidYMid meet" role="img" aria-label="Where every car is on the track"><path d="${path}" class="track" style="stroke-width:${(r * 0.9).toFixed(1)}"/>${turns}${dots}</svg>`);
    for (const el of box.querySelectorAll("circle[data-i]")) S.mapDots.set(Number(el.dataset.i), el);
    S.mapPts = pts;
    S.inRecT = null;
  }

  /** Each car's dot, moved smoothly between the second-apart frames; grey in the pits, hidden once it's left the server. */
  function drawMapDots(recT) {
    const tl = S.tl, pts = S.mapPts;
    if (!tl || !pts || S.mapDots.size === 0) return;
    const i = Math.max(0, indexAtOrBefore(tl.frames, recT)), f0 = tl.frames[i], f1 = tl.frames[Math.min(tl.frames.length - 1, i + 1)];
    const u = f1.t > f0.t ? Math.min(1, Math.max(0, (recT - f0.t) / (f1.t - f0.t))) : 0, next = new Map(f1.cars.map(r => [r[C.IDX], r]));
    for (const [idx, dot] of S.mapDots) {
      const r = f0.cars.find(x => x[C.IDX] === idx), p = r && r[C.STATE] !== STATE.GONE ? dotAt(pts, r[C.PCT], next.get(idx)?.[C.PCT], u) : null;
      if (!p) { dot.setAttribute("visibility", "hidden"); continue; }
      dot.setAttribute("cx", p[0].toFixed(1));
      dot.setAttribute("cy", p[1].toFixed(1));
      dot.setAttribute("visibility", "visible");
      dot.classList.toggle("pit", r[C.STATE] === STATE.PIT_ROAD || r[C.STATE] === STATE.STALL);
      dot.classList.toggle("off", r[C.STATE] === STATE.OFF);
    }
  }

  /** The inputs and the map follow the clock up to 30 times a second, and only when it moved (or after a seek). */
  function drawLoop(now) {
    requestAnimationFrame(drawLoop);
    if (!S.tl || document.hidden || now - S.drawnAtMs < DRAW_MS) return;
    const recT = currentRecT(now, linkedAnchor());
    if (num(S.inRecT) && Math.abs(recT - S.inRecT) < 0.005) return;
    S.drawnAtMs = now;
    S.inRecT = recT;
    drawInputs(recT);
    drawMapDots(recT);
  }

  // ---------- Events: a click jumps there (his, 12-30) ----------

  const EV_LABEL = Object.freeze({ mine: "Your stops", caution: "Cautions", incident: "Incidents", lap: "Laps", car: "Other cars" });

  /** The chips with their counts, and the list the chips show; the highlight is drawn again by the next tick. */
  function drawEvents() {
    const tl = S.tl;
    S.evShown = shownEvents(S.events, S.evOn);
    S.evAt = -1;
    for (const b of document.querySelectorAll("#ev-chips button")) {
      const k = b.dataset.kind, n = S.events.filter(e => e.kind === k).length;
      b.setAttribute("aria-pressed", String(S.evOn[k] !== false));
      const html = `${EV_LABEL[k]} <small>${n}</small>`;
      if (b.innerHTML !== html) b.innerHTML = html;
    }
    if (!tl) { setHtml($("ev-list"), ""); return; }
    const at = t => clockText(t - (tl.greenS ?? tl.startS));
    const li = (e, i) => `<li class="ev-${e.kind}${e.cls ? ` ${e.cls}` : ""}"><button type="button" data-i="${i}"><time>${at(e.t)}</time>`
      + `${e.kind === "car" ? chip(tl, e.classId, "") : ""}<span class="what">${esc(e.text)}</span>${e.detail ? `<small>${esc(e.detail)}</small>` : ""}</button></li>`;
    setHtml($("ev-list"), S.evShown.map(li).join("") || `<li class="none">No events of these kinds.</li>`);
  }

  /** A click starts this many seconds before its event, to get his bearings (his, 12-30: "have it start 3 seconds before the
   *  event actually happens"); 0 to 30, a view preference. */
  const EV_LEAD = Object.freeze({ min: 0, max: 30, start: 3 });
  const evLeadOf = v => (num(v) && v >= EV_LEAD.min && v <= EV_LEAD.max ? Math.round(v) : EV_LEAD.start);

  /** The event coming up within the lead-in (or the last one before it) is marked, so a click marks the event clicked, not the
   *  one above (12-30: a seek lands a fraction before its second), and kept in view unless he's been scrolling the list. */
  function drawEventNow(recT, now) {
    if ($("ev-panel").hidden || !S.tl) return;
    const k = indexAtOrBefore(S.evShown, recT + S.evLead + 0.5);
    if (k === S.evAt) return;
    const list = $("ev-list"), was = list.querySelector('[aria-current="true"]'), btn = k >= 0 ? list.querySelector(`button[data-i="${k}"]`) : null;
    was?.removeAttribute("aria-current");
    S.evAt = k;
    if (!btn) return;
    btn.setAttribute("aria-current", "true");
    if (S.evUserAtMs > 0 && now - S.evUserAtMs < 4000) return; // he's reading another part of the list (0: he hasn't)
    const top = btn.offsetTop, h = btn.offsetHeight;
    if (top < list.scrollTop || top + h > list.scrollTop + list.clientHeight) list.scrollTop = Math.max(0, top - list.clientHeight / 3);
  }

  function wireEvents() {
    const list = $("ev-list"), saved = obj(loadStored(KEYS.events, null)) ?? {};
    for (const k of EVENT_KINDS) S.evOn[k] = saved[k] !== false;
    S.evLead = evLeadOf(loadStored(KEYS.evLead, EV_LEAD.start));
    const lead = $("ev-lead");
    lead.value = String(S.evLead);
    lead.addEventListener("change", () => { S.evLead = evLeadOf(Number(lead.value)); lead.value = String(S.evLead); store(KEYS.evLead, S.evLead); S.evAt = -1; });
    list.addEventListener("click", e => {
      const b = e.target.closest("button[data-i]"), ev = b ? S.evShown[Number(b.dataset.i)] : null;
      if (!ev) return;
      S.evUserAtMs = 0;
      seekRec(Math.max(S.tl?.startS ?? 0, ev.t - S.evLead)); // as the strip and Green flag do: synced, the video seeks there
    });
    for (const type of ["wheel", "touchstart", "pointerdown", "keydown"]) list.addEventListener(type, () => { S.evUserAtMs = performance.now(); }, { passive: true });
    for (const b of document.querySelectorAll("#ev-chips button")) {
      b.addEventListener("click", () => {
        S.evOn[b.dataset.kind] = S.evOn[b.dataset.kind] === false;
        store(KEYS.events, S.evOn);
        drawEvents();
      });
    }
    const tabs = [$("tab-said"), $("tab-ev")];
    const show = (tab, focus) => {
      for (const t of tabs) { t.setAttribute("aria-selected", String(t === tab)); t.tabIndex = t === tab ? 0 : -1; $(t.getAttribute("aria-controls")).hidden = t !== tab; }
      store(KEYS.tab, tab.id);
      S.evAt = -1;
      if (focus) tab.focus();
    };
    for (const t of tabs) {
      t.addEventListener("click", () => show(t, false));
      t.addEventListener("keydown", e => { if (e.key === "ArrowLeft" || e.key === "ArrowRight") { e.preventDefault(); show(tabs[1 - tabs.indexOf(t)], true); } });
    }
    show(tabs.find(t => t.id === str(loadStored(KEYS.tab, null))) ?? tabs[0], false);
  }

  // ---------- The clocks: typed into, Enter jumps there (his, 12-30: "type the time i want to link with"; Sync, his word since) ----------

  /** A clock shows the time, unless he's typing in it. */
  function setClock(el, text, enabled = true) {
    el.disabled = !enabled;
    if (document.activeElement !== el && el.value !== text) el.value = text;
  }

  /** A typed time, applied: Session and Since green move the wall (linked, the video seeks with it); Video seeks the video only. */
  function applyClock(el) {
    const s = parseClock(el.value), tl = S.tl, msg = $("ck-msg");
    if (s === null) { msg.textContent = "Type a time like 95, 1:35 or 1:02:05 (− for before the green)."; msg.hidden = false; return false; }
    if (el.id === "ck-video") {
      if (!S.source?.ready) { msg.textContent = "No video to move."; msg.hidden = false; return false; }
      S.source.seek(Math.max(0, s));
      if (S.source.read) S.source.read = { ...S.source.read, yt: Math.max(0, s), atMs: performance.now() };
    } else if (!tl) {
      msg.textContent = "No session loaded yet."; msg.hidden = false; return false;
    } else if (el.id === "ck-green" && !num(tl.greenS)) {
      msg.textContent = "This session has no green flag: type the Session time."; msg.hidden = false; return false;
    } else {
      seekRec((el.id === "ck-green" ? tl.greenS : tl.startS) + s);
    }
    msg.hidden = true;
    return true;
  }

  function wireClocks() {
    for (const el of [$("ck-sess"), $("ck-green"), $("ck-video")]) {
      el.addEventListener("focus", () => el.select());
      el.addEventListener("keydown", e => {
        if (e.key === "Enter") { e.preventDefault(); if (applyClock(el)) el.blur(); }
        else if (e.key === "Escape") { e.preventDefault(); $("ck-msg").hidden = true; el.blur(); }
      });
      el.addEventListener("blur", () => { el.value = ""; }); // the next tick puts the time back
    }
  }

  // ---------- The strip along the bottom ----------

  function drawStrip(tl) {
    const span = tl.endS - tl.startS, at = t => `${(Math.min(Math.max((t - tl.startS) / span, 0), 1) * 100).toFixed(3)}%`;
    const cautions = tl.cautions.map(c => `<i class="c" style="left:${at(c.from)};width:calc(${at(c.to)} - ${at(c.from)})" title="Caution"></i>`);
    const calls = tl.calls.slice(0, LIMITS.marks).map(c => `<i class="k ${c.who}" style="left:${at(c.t)}"></i>`);
    const stops = (tl.stopsByCar.get(tl.me) ?? []).map(s => `<i class="s" style="left:${at(s.t)}" title="Your stop${int(s.lap) ? `, lap ${s.lap}` : ""}"></i>`);
    const flags = [tl.greenS, tl.checkeredS].filter(num).map(t => `<i class="f" style="left:${at(t)}"></i>`);
    setHtml($("tm-marks"), [...cautions, ...calls, ...stops, ...flags].join(""));
    const range = $("tm-range");
    range.min = String(tl.startS);
    range.max = String(tl.endS);
    range.step = String(Math.min(tl.stepS, 1));
    $("tm-start").textContent = clockText(0);
    $("tm-end").textContent = clockText(span);
  }

  function drawCursor(tl, recT) {
    const pct = `${(Math.min(Math.max((recT - tl.startS) / (tl.endS - tl.startS), 0), 1) * 100).toFixed(2)}%`;
    const cur = $("tm-cursor");
    if (cur.style.left !== pct) cur.style.left = pct;
    if (!S.dragging && document.activeElement !== $("tm-range")) $("tm-range").value = String(recT);
  }

  function onStripInput() {
    const t = Number($("tm-range").value), now = performance.now();
    if (!linkedAnchor()) { seekRec(t); return; }
    if (now - S.seekAtMs > 300) { S.seekAtMs = now; seekRec(t); } // YouTube gets a seek at most every 0.3 s while dragging
  }

  // ---------- The bar: clocks, link state, play, speed, jumps, nudges, Link ----------

  function renderBar(recT, anchor) {
    const tl = S.tl, rate = anchor ? S.source.read.rate : S.own.rate, playing = anchor ? S.source.read.playing : S.own.playing;
    const yt = S.source?.read ? videoNow(performance.now()) : null;
    // His lap and the race's clock left, up here beside the session's (01-01, his: "there's no session time left or lap number").
    const now = tl ? tl.frames[Math.max(0, indexAtOrBefore(tl.frames, recT))] : null;
    setText($("ck-lap"), num(now?.me?.lap) ? String(now.me.lap) : DASH);
    setText($("ck-left"), num(now?.timeLeftS) ? clockText(now.timeLeftS) : num(now?.lapsLeft) ? `${now.lapsLeft} laps` : DASH);
    setClock($("ck-sess"), tl ? clockText(recT - tl.startS) : DASH, !!tl);
    setClock($("ck-green"), tl && num(tl.greenS) ? clockText(recT - tl.greenS) : DASH, !!tl && num(tl.greenS));
    setClock($("ck-video"), S.video && num(yt) ? clockText(yt) : DASH, !!S.video && num(yt));
    setText($("ck-rate"), rateText(rate));
    setText($("pw-play"), playing ? "Pause" : "Play");
    const state = !S.video ? "No video: the wall runs on its own clock" : anchor ? "Synced" : "Not synced";
    setText($("ck-state"), state);
    $("ck-state").classList.toggle("on", !!anchor);
    const out = tl && (recT < tl.frames[0].t || recT > tl.endS);
    setText($("ck-edge"), !tl ? "" : recT < tl.frames[0].t ? "Before the data starts" : recT > tl.endS ? "After the data ends" : "");
    $("ck-edge").hidden = !out;
    drawControls(anchor);
  }

  function drawControls(anchor) {
    const canLink = !!S.tl && !!S.source?.ready && !!S.source?.read;
    const link = $("pw-link");
    setText(link, anchor ? "Unsync" : "Sync");
    link.disabled = !anchor && !canLink;
    link.setAttribute("aria-pressed", String(!!anchor));
    for (const b of document.querySelectorAll("#pw-shift button")) b.disabled = !anchor;
    const rates = anchor ? S.source.rates : OWN_RATES, now = anchor ? S.source.read.rate : S.own.rate;
    for (const b of document.querySelectorAll("#pw-rates button")) {
      const r = Number(b.dataset.r);
      b.disabled = !rates.includes(r);
      b.setAttribute("aria-pressed", String(r === now));
    }
    $("pw-hint").hidden = !S.video || !!anchor;
  }

  function togglePlay() {
    const a = linkedAnchor(), now = performance.now();
    if (a) { if (S.source.read.playing) S.source.pause(); else S.source.play(); return; }
    setOwn(ownNow(now), now, { playing: !S.own.playing });
  }

  function setRate(r) {
    const a = linkedAnchor(), now = performance.now();
    if (!OWN_RATES.includes(r)) return;
    if (a) { S.source.setRate(r); return; }
    setOwn(ownNow(now), now, { rate: r });
  }

  /** Nudge: d seconds back or on. Synced, the video and the wall move together (12-31, his: "i was expecting the nudge buttons
   *  when synced to back and forward the video too"); not synced, only the wall's own clock moves, which is how a sync point is
   *  fine-tuned: Unsync, nudge the wall, Sync. */
  function nudge(d) {
    const a = linkedAnchor(), now = performance.now();
    if (!S.tl || !num(d)) return;
    const from = currentRecT(now, a);
    seekRec(from + d);
    setStatus(nudgeText(d, from + d, a ? "the video with it" : "not synced: the wall's own clock; Sync keeps it"));
  }

  /** Synced, the wall d seconds later (+) or earlier (−) against the video, the video playing on: the sync point moves and is saved
   *  (12-31, his: "i'm just tryna sync the bloody throttle with the video"). */
  function shiftSync(d) {
    const a = linkedAnchor();
    if (!S.tl || !num(d)) return;
    if (!a) { setStatus("Sync first: this moves the wall against the video once they're synced."); return; }
    void writeAnchor(a.id, { yt: a.yt, rec: a.rec + d }); // writeAnchor shows its own failures
    const off = a.rec + d - S.tl.greenS;
    setStatus(`Wall ${signedTenths(d)} s against the video${num(off) ? `: video ${clockText(a.yt)} is ${off < 0 ? "−" : ""}${clockText(Math.abs(off))} from the green` : ""}. Saved.`);
  }

  /** What a nudge did, to the tenth (12-30, his: "nudge buttons don't seem to work": the clocks show whole seconds, so a tenth
   *  moved nothing he could see). */
  const signedTenths = v => `${v >= 0 ? "+" : "−"}${Math.abs(v).toFixed(1)}`;
  function nudgeText(d, recT, how) {
    const since = recT - (S.tl.greenS ?? S.tl.startS), whole = Math.trunc(Math.abs(since)), tenth = Math.floor((Math.abs(since) - whole) * 10);
    return `Wall ${signedTenths(d)} s: now ${since < 0 ? "−" : ""}${clockText(whole)}.${tenth} (${how}).`;
  }

  /** Jump to his next (dir 1) or previous (dir -1) lap crossing from where the wall is. */
  function jumpLap(dir) {
    if (!S.tl) return;
    const t = S.lastRecT, laps = S.tl.laps;
    const target = dir > 0 ? laps.find(l => l.t > t + 0.5) : laps.findLast(l => l.t < t - 0.5);
    if (target) seekRec(target.t); else setStatus(dir > 0 ? "No lap crossing after this point." : "No lap crossing before this point.");
  }

  function toggleLink() {
    const a = linkedAnchor(), now = performance.now();
    if (a) {
      setOwn(currentRecT(now, a), now, { playing: false });
      void writeAnchor(a.id, null); // writeAnchor shows its own failures
      setStatus("Unsynced: the wall stays where it was. Line it up again and press Sync.");
    } else {
      const yt = videoNow(now);
      if (!S.tl || !num(yt)) return;
      void writeAnchor(S.pickId, { yt, rec: ownNow(now) }); // writeAnchor shows its own failures
      S.follow = true;
      store(KEYS.follow, true);
      setStatus(`Synced: video ${clockText(yt)} is session ${clockText(ownNow(now) - S.tl.startS)}. Any speed now follows the video.`);
    }
    S.picker.set(pickerItems());
    drawFollow();
  }

  // ---------- Panels sized by hand: the gaps between them drag; saved on this PC per layout, a double-click puts it back ----------

  /** The layout the sizes belong to: the video docked in the grid, or the wall without it. */
  const layoutKey = () => (document.body.dataset.mode === "docked" ? "docked" : "wall");

  /** The grid as drawn now: its tracks in px, its areas, its gaps and padding. */
  function gridNow() {
    const m = document.querySelector("main"), cs = getComputedStyle(m), px = t => String(t).split(" ").map(Number.parseFloat).filter(num);
    return { m, cols: px(cs.gridTemplateColumns), rows: px(cs.gridTemplateRows), areas: parseAreas(cs.gridTemplateAreas),
      cgap: numOr(Number.parseFloat(cs.columnGap), 0), rgap: numOr(Number.parseFloat(cs.rowGap), 0),
      padL: numOr(Number.parseFloat(cs.paddingLeft), 0), padT: numOr(Number.parseFloat(cs.paddingTop), 0) };
  }

  /** Columns and rows as weights of the sizes given, so they keep their share when the window changes; the video's row stays auto. */
  function setTracks(g, cols, rows) {
    g.m.style.gridTemplateColumns = cols.map(w => `minmax(${LAYOUT.minColPx}px,${w.toFixed(1)}fr)`).join(" ");
    g.m.style.gridTemplateRows = rows.map((h, r) => (g.areas[r]?.includes("video") ? "auto" : `minmax(${LAYOUT.minRowPx}px,${h.toFixed(1)}fr)`)).join(" ");
  }

  /** The page's own grid, then his sizes for this layout when they fit it; the gaps drawn again. */
  function applyLayout() {
    const m = document.querySelector("main");
    m.style.gridTemplateColumns = "";
    m.style.gridTemplateRows = "";
    const g = gridNow(), mine = obj(obj(loadStored(KEYS.layout, {}))?.[layoutKey()]);
    const fits = mine && Array.isArray(mine.cols) && Array.isArray(mine.rows) && mine.cols.length === g.cols.length
      && mine.rows.length === g.rows.length && mine.cols.every(num) && mine.rows.every(num) && g.cols.length > 1;
    if (fits) setTracks(g, mine.cols, mine.rows);
    drawGutters();
  }

  function saveLayout() {
    const g = gridNow(), all = obj(loadStored(KEYS.layout, {})) ?? {};
    store(KEYS.layout, { ...all, [layoutKey()]: { cols: g.cols, rows: g.rows } });
  }

  function resetLayout() {
    const all = obj(loadStored(KEYS.layout, {})) ?? {};
    delete all[layoutKey()];
    store(KEYS.layout, all);
    applyLayout();
    setStatus("Panels back to their own sizes.");
  }

  /** A handle on every gap that can be dragged; none when the wall is one column (a narrow window). */
  function drawGutters() {
    const g = gridNow();
    for (const el of g.m.querySelectorAll(":scope > .gut")) el.remove();
    if (g.cols.length < 2 || g.areas.length !== g.rows.length || g.areas[0].length !== g.cols.length) return;
    const at = (px, gap, pad) => px.reduce((acc, v, i) => (acc.push(i === 0 ? pad : acc[i - 1] + px[i - 1] + gap), acc), []);
    const x = at(g.cols, g.cgap, g.padL), y = at(g.rows, g.rgap, g.padT);
    for (const run of gutterRuns(g.areas)) {
      const el = document.createElement("div"), col = run.kind === "col";
      el.className = `gut ${run.kind}`;
      el.title = "Drag to size the panels; double-click to put them back";
      const mid = col ? x[run.i] + g.cols[run.i] + g.cgap / 2 : y[run.i] + g.rows[run.i] + g.rgap / 2;
      const from = col ? y[run.from] : x[run.from], to = col ? y[run.to] + g.rows[run.to] : x[run.to] + g.cols[run.to];
      Object.assign(el.style, col ? { left: `${mid}px`, top: `${from}px`, height: `${to - from}px` } : { top: `${mid}px`, left: `${from}px`, width: `${to - from}px` });
      el.addEventListener("pointerdown", e => startGutterDrag(e, run));
      el.addEventListener("dblclick", resetLayout);
      g.m.append(el);
    }
  }

  /** Drags one gap: the two tracks either side change, the rest stay; saved when let go. */
  function startGutterDrag(e, run) {
    if (e.button !== 0) return;
    e.preventDefault();
    const el = e.currentTarget, g = gridNow(), col = run.kind === "col", p0 = col ? e.clientX : e.clientY;
    const px0 = col ? g.cols : g.rows, min = col ? LAYOUT.minColPx : LAYOUT.minRowPx, pos0 = Number.parseFloat(col ? el.style.left : el.style.top);
    el.setPointerCapture(e.pointerId);
    el.classList.add("on");
    document.body.classList.add("moving"); // the video's frame doesn't take the pointer mid-drag
    const move = ev => {
      const next = moveGap(px0, run.i, (col ? ev.clientX : ev.clientY) - p0, min);
      setTracks(g, col ? next : g.cols, col ? g.rows : next);
      el.style[col ? "left" : "top"] = `${pos0 + next[run.i] - px0[run.i]}px`;
    };
    const up = () => {
      el.removeEventListener("pointermove", move);
      el.removeEventListener("pointerup", up);
      el.removeEventListener("pointercancel", up);
      document.body.classList.remove("moving");
      saveLayout();
      drawGutters();
    };
    el.addEventListener("pointermove", move);
    el.addEventListener("pointerup", up);
    el.addEventListener("pointercancel", up);
  }

  /** The gaps follow the window and the panels' own changes (a frame at most). */
  function wireGutters() {
    let queued = false;
    new ResizeObserver(() => {
      if (queued) return;
      queued = true;
      requestAnimationFrame(() => { queued = false; if (!document.body.classList.contains("moving")) drawGutters(); });
    }).observe(document.querySelector("main"));
  }

  // ---------- The tick and the wiring ----------

  function tick() {
    const now = performance.now();
    S.source?.poll(now);
    if (S.mode === "popout" && S.popup?.closed) { S.popup = null; setMode("docked"); }
    if (S.source?.error) { setStatus(S.source.error, true); S.source.error = ""; }
    followVideo(now);
    const a = linkedAnchor();
    if (S.wasLinked && !a) setOwn(S.lastRecT, now, { playing: false }); // the video went away: the wall stays where it was
    const recT = currentRecT(now, a);
    S.wasLinked = !!a;
    S.lastRecT = recT;
    renderBar(recT, a);
    if (S.tl && !document.hidden) { renderWall(recT); drawEventNow(recT, now); }
  }

  function wireBar() {
    $("pw-yt").addEventListener("submit", e => { e.preventDefault(); void attachPasted($("pw-url").value); }); // shows its own failures
    $("pw-vid-remove").addEventListener("click", () => void removeFromRecording()); // shows its own failures
    for (const b of document.querySelectorAll("#pw-modes button")) b.addEventListener("click", () => setMode(b.dataset.mode));
    $("vid-dock").addEventListener("click", () => setMode("docked"));
    $("vid-pop").addEventListener("click", () => setMode("popout"));
    $("pw-play").addEventListener("click", togglePlay);
    for (const b of document.querySelectorAll("#pw-rates button")) b.addEventListener("click", () => setRate(Number(b.dataset.r)));
    for (const b of document.querySelectorAll("#pw-transport button.nudge")) b.addEventListener("click", () => nudge(Number(b.dataset.d)));
    for (const b of document.querySelectorAll("#pw-shift button")) b.addEventListener("click", () => shiftSync(Number(b.dataset.d)));
    $("pw-green").addEventListener("click", () => { if (S.tl) seekRec(S.tl.greenS ?? S.tl.startS); });
    $("pw-prev").addEventListener("click", () => jumpLap(-1));
    $("pw-next").addEventListener("click", () => jumpLap(1));
    $("pw-link").addEventListener("click", toggleLink);
    $("pw-follow").addEventListener("click", () => {
      S.follow = !S.follow;
      store(KEYS.follow, S.follow);
      drawFollow();
    });
    const range = $("tm-range");
    range.addEventListener("input", onStripInput);
    range.addEventListener("change", () => seekRec(Number(range.value)));
    range.addEventListener("pointerdown", () => { S.dragging = true; });
    range.addEventListener("pointerup", () => { S.dragging = false; });
  }

  function wallPage() {
    if (typeof window.somaPicker !== "function") throw new Error("pitwall.js needs picker.js loaded first");
    S.picker = window.somaPicker($("pw-session"), {
      label: "Session", placeholder: "Type a track, day or session…", none: "No session matches", choose: id => selectSession(id, true),
    });
    S.vidPicker = window.somaPicker($("pw-vid-pick"), {
      label: "This recording's videos", placeholder: "Pick a video…", none: "No video matches", choose: id => void chooseVideo(id), // shows its own failures
    });
    S.addPicker = window.somaPicker($("pw-vid-add"), {
      label: "Add this video to another recording", placeholder: "Add this video to another recording…", none: "No other recording matches",
      choose: key => void addToRecording(key), // shows its own failures
    });
    S.channel = new BroadcastChannel(CHANNEL);
    S.channel.onmessage = onChannel;
    const savedMode = str(loadStored(KEYS.mode, "docked"));
    S.mode = MODES.includes(savedMode) && savedMode !== "popout" ? savedMode : "docked";
    S.follow = loadStored(KEYS.follow, true) !== false;
    wireBar();
    wireEvents();
    wireClocks();
    wirePip();
    wireGutters();
    drawMode();
    drawFollow();
    // The browser's old links go to Soma first, so the list's marks count them; each recording then loads its own video.
    void migrateAnchors().catch(e => console.warn("Pit wall: the browser's sync points weren't moved; they stay for next time", e))
      .then(loadSessions); // loadSessions shows its own failures
    setInterval(tick, 200);
    requestAnimationFrame(drawLoop);
    stayOpen();
  }

  /** Soma stops when its last page closes (12-25), and after 10 min with no page and no iRacing: the pit wall is a page too,
   *  so watching a race back keeps Soma up with its main window closed. A minute between checks (a page is gone after 2). */
  function stayOpen() {
    const page = `pw${Date.now().toString(36)}${Math.random().toString(36).slice(2, 8)}`;
    const seen = () => {
      fetch(`/api/state?page=${page}`, { cache: "no-store", signal: AbortSignal.timeout(5000) })
        .then(r => { if (!r.ok) throw new Error(String(r.status)); })
        .catch(e => console.warn("pit wall: Soma didn't answer; trying again in a minute, the wall plays on from what it has", e));
    };
    seen();
    setInterval(seen, 60 * 1000);
    addEventListener("pagehide", () => navigator.sendBeacon(`/api/closing?page=${page}`, new Blob(["{}"], { type: "application/json" })));
  }

  if (document.body.dataset.page === "video") void videoPage(); // videoPage shows its own failures in the window
  else wallPage();
})();
