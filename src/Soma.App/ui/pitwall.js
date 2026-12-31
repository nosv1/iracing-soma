// Pit wall for watching a race back (12-30, his): "when I do watch the race back, I can run that while I watch the race. So I can
// see what Soma thinks the numbers are in terms of strategies and other race outlooks versus what's actually happening on track."
// One file for both pages: /pitwall (the wall, his video docked, floating over it, or popped out) and /pitwall-video.html (the
// pop-out window, for a second monitor). The wall follows the video's clock, so any playback speed works. Sync: one point per
// session, { yt: video seconds, rec: session seconds }, and recT = rec + (ytNow - yt). The sums are Soma's (/api/pitwall);
// this only asks, lines up and draws. The pure part at the top is exported for node tests.
(() => {
  "use strict";

  // ---------- Pure: limits, parsing, sync math, formatting (no DOM) ----------

  // Rule 3: caps on everything read from outside.
  const LIMITS = Object.freeze({
    bodyChars: 96e6, frames: 100000, carsPerFrame: 128, calls: 5000, stops: 2000, classes: 32, carMeta: 128,
    recordings: 500, sessionsPer: 16, laps: 2000, cautions: 300, marks: 1500, videos: 50, anchorsPer: 12,
  });
  // A car's row in a frame (the contract's order).
  const C = Object.freeze({ IDX: 0, POS: 1, CLASS_POS: 2, LAPS: 3, PCT: 4, GAP: 5, LAST: 6, BEST: 7, TYPICAL: 8, STOPS: 9, STATE: 10, RACE_GAP: 11 });
  const STATE = Object.freeze({ TRACK: 0, PIT_ROAD: 1, STALL: 2, OFF: 3, GONE: 4 });
  const DASH = "–";
  const READ_STALE_MS = 1500; // a video read older than this isn't run forward: the source has gone quiet
  const ID_RE = /^[A-Za-z0-9_-]{11}$/;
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

  /** The point whose video time is the latest at or before ytNow; before them all, the earliest; null with none. */
  function pickAnchor(list, ytNow) {
    if (!Array.isArray(list) || list.length === 0 || !num(ytNow)) return null;
    let best = null, first = null;
    for (const a of list.slice(0, LIMITS.anchorsPer * 4)) {
      if (!num(a?.yt)) continue;
      if (!first || a.yt < first.yt) first = a;
      if (a.yt <= ytNow && (!best || a.yt > best.yt)) best = a;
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
    tl.laps = lapCrossings(frames, tl.me);
    tl.cautions = cautionSpans(frames);
    tl.stopsByCar = attachPredictions(tl);
    return tl;
  }

  function validateSessions(raw) {
    if (!obj(raw) || !Array.isArray(raw.recordings)) throw new Error("Soma's list of recordings isn't the shape this page reads.");
    return raw.recordings.slice(0, LIMITS.recordings).filter(r => obj(r) && typeof r.key === "string" && r.key).map(r => ({
      key: r.key, label: str(r.label) ?? r.key,
      sessions: (Array.isArray(r.sessions) ? r.sessions.slice(0, LIMITS.sessionsPer) : []).filter(s => obj(s) && int(s.num))
        .map(s => ({ num: s.num, type: str(s.type) ?? "", label: str(s.label) ?? str(s.type) ?? `Session ${s.num}` })),
    })).filter(r => r.sessions.length > 0);
  }

  const PURE = {
    LIMITS, C, parseVideoId, toRec, toYt, extrapolate, pickAnchor, indexAtOrBefore, clockText, lapTime, signed,
    validateTimeline, validateSessions, lapCrossings, cautionSpans,
  };
  if (typeof module === "object" && module.exports) { module.exports = PURE; return; }

  // ---------- Browser: storage, YouTube, the video source ----------

  const $ = id => document.getElementById(id);
  const CHANNEL = "soma-pitwall";
  const KEYS = Object.freeze({ anchors: "soma.pitwall.anchors", video: "soma.pitwall.video", mode: "soma.pitwall.mode", pip: "soma.pitwall.pip", pick: "soma.pitwall.pick", follow: "soma.pitwall.follow" });

  /** A stored value, or the fallback when it's missing or unreadable (said in the console, never thrown: the page still works). */
  function loadStored(key, fallback) {
    const s = localStorage.getItem(key);
    if (s === null) return fallback;
    try { return JSON.parse(s); } catch (e) { console.warn(`Pit wall: ${key} unreadable, using the default`, e); return fallback; }
  }
  const store = (key, v) => localStorage.setItem(key, JSON.stringify(v));

  // The linked points: { [videoId]: { ["key|session"]: { yt, rec, at } } }, capped per video and in videos.
  function allAnchors() { return obj(loadStored(KEYS.anchors, {})) ?? {}; }
  function anchorsOf(videoId) {
    const forVideo = obj(allAnchors()[videoId]) ?? {};
    return Object.entries(forVideo).filter(([, a]) => obj(a) && num(a.yt) && num(a.rec)).map(([id, a]) => ({ id, yt: a.yt, rec: a.rec, at: numOr(a.at, 0) }));
  }
  const newest = m => Math.max(0, ...Object.values(m).map(a => numOr(a?.at, 0)));
  function keepNewest(map, cap, age) {
    const keys = Object.keys(map).sort((a, b) => age(map[b]) - age(map[a]));
    for (const k of keys.slice(cap)) delete map[k];
  }
  function saveAnchor(videoId, id, a) {
    const all = allAnchors(), forVideo = obj(all[videoId]) ?? {};
    forVideo[id] = { yt: a.yt, rec: a.rec, at: Date.now() };
    keepNewest(forVideo, LIMITS.anchorsPer, x => numOr(x?.at, 0));
    all[videoId] = forVideo;
    keepNewest(all, LIMITS.videos, m => newest(obj(m) ?? {}));
    store(KEYS.anchors, all);
  }
  function dropAnchor(videoId, id) {
    const all = allAnchors();
    if (!obj(all[videoId])) return;
    delete all[videoId][id];
    store(KEYS.anchors, all);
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
    src.read = { yt, rate, playing: state === 1, atMs: now };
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
  // pickId: the session shown; follow: the session follows the video's linked points; videoId: his video; mode: docked, pip,
  // popout or none; source: where the video's time comes from (a player here, or the pop-out over the channel); popup: the
  // pop-out window; own: the wall's own clock (no video, or not linked yet); loading: the latest load, so a late answer is dropped;
  // drawn: each panel's last HTML, so the DOM changes only when the text does; wasLinked / lastRecT: last tick's, for a smooth
  // hand-over to the own clock; seekAtMs: the last seek sent while dragging the strip; dragging: the strip is held;
  // starting: the latest player start, so an older one finishing late is thrown away.
  const S = {
    recordings: [], tl: null, cache: new Map(), pickId: "", follow: true, videoId: null, mode: "docked", source: null, popup: null,
    own: { recT: 0, atMs: 0, rate: 1, playing: false }, loading: 0, drawn: new Map(), wasLinked: false, lastRecT: 0, seekAtMs: 0,
    dragging: false, lastKey: "", picker: null, channel: null, starting: 0,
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

  async function getJson(url, ms, maxChars) {
    const r = await fetch(url, { signal: AbortSignal.timeout(ms) });
    const len = Number(r.headers.get("content-length"));
    if (num(len) && len > maxChars) throw new Error(`Soma's answer is ${Math.round(len / 1e6)} MB, more than the page reads.`);
    const text = await r.text();
    if (text.length > maxChars) throw new Error("Soma's answer is more than the page reads.");
    const body = text ? JSON.parse(text) : null;
    return { status: r.status, ok: r.ok, body };
  }

  // The own clock: no video, or the video isn't linked to this session yet.
  const ownNow = now => S.own.playing ? S.own.recT + (now - S.own.atMs) / 1000 * S.own.rate : S.own.recT;
  function setOwn(recT, now, patch = {}) { S.own = { ...S.own, ...patch, recT, atMs: now }; }

  /** The linked point for the session shown, when his video is the clock. */
  function linkedAnchor() {
    if (!S.videoId || !S.source?.read || !S.pickId) return null;
    return anchorsOf(S.videoId).find(a => a.id === S.pickId) ?? null;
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
    setStatus(`Soma is reading this session from its recording: ${Math.round(done / 60)} of ${Math.round(of / 60)} minutes.`);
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
    if (!linkedAnchor() && !(S.own.recT >= tl.startS && S.own.recT <= tl.endS)) setOwn(tl.greenS ?? tl.startS, performance.now(), { playing: false });
    const dropped = [b.frames ? `${b.frames} frames` : "", b.rows ? `${b.rows} car rows` : ""].filter(Boolean).join(" and ");
    setStatus(dropped ? `${tl.track}: ${dropped} were malformed and left out.` : `${tl.track} · ${tl.type}`, !!dropped);
    if (b.unsorted) console.warn("Pit wall: frames came out of order and were sorted");
  }

  function clearWall() {
    for (const id of ["p-stand", "p-fuel", "p-cond", "p-rel", "p-said", "tm-marks"]) setHtml($(id), "");
    S.lastKey = "";
  }

  // ---------- Choosing the session; following the video ----------

  const sessionId = (rec, s) => `${rec.key}|${s.num}`;
  function pickerItems() {
    const linked = new Set(S.videoId ? anchorsOf(S.videoId).map(a => a.id) : []);
    const items = [];
    for (const rec of S.recordings) {
      for (const s of rec.sessions) {
        const id = sessionId(rec, s);
        items.push({ value: id, title: `${rec.label} · ${s.label}`, detail: `${s.type}${linked.has(id) ? " · linked to this video" : ""}` });
      }
    }
    return items;
  }

  function selectSession(id, manual) {
    if (!id) return;
    if (manual) { S.follow = false; store(KEYS.follow, false); }
    if (id === S.pickId) { drawFollow(); return; }
    // Leaving a session: the own clock starts where the new one's point says, else at its green flag (onTimeline).
    S.pickId = id;
    store(KEYS.pick, id);
    S.picker.set(pickerItems(), id);
    drawFollow();
    void loadTimeline(id); // loadTimeline shows its own failures in the status line
  }

  function followVideo(now) {
    if (!S.follow || !S.videoId) return;
    const a = pickAnchor(anchorsOf(S.videoId), videoNow(now));
    if (a && a.id !== S.pickId && S.recordings.some(r => r.sessions.some(s => sessionId(r, s) === a.id))) selectSession(a.id, false);
  }

  function drawFollow() {
    const btn = $("pw-follow"), has = !!S.videoId && anchorsOf(S.videoId).length > 0;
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
    const id = S.videoId, token = ++S.starting;
    stopSource();
    if (!id) return;
    try {
      const src = await makeLocalSource($("vid-host"), id, at);
      // A newer start, another video or another place since: this player isn't wanted (left alive, it would play on unseen).
      if (token !== S.starting || S.videoId !== id || (S.mode !== "docked" && S.mode !== "pip")) { src.destroy(); return; }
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
    if (S.mode !== "popout") adoptPopout(m.v); // a pop-out left open from before a reload
    if (S.source?.kind !== "remote" || S.source.id !== m.v) S.source = remoteSource(m.v);
    S.source.read = { yt: m.yt, rate: m.rate, playing: m.playing === true, atMs: performance.now() };
    if (Array.isArray(m.rates)) S.source.rates = m.rates.filter(num).slice(0, 16);
  }

  function adoptPopout(v) {
    stopSource();
    S.videoId = v;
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
    if (mode === "popout") S.source = remoteSource(S.videoId);
    else if (mode !== "none" && S.source?.kind !== "local") void startLocal(yt, playing); // startLocal shows its own failures
  }

  /** Opens the pop-out where the video is (playing on if it was, when the browser lets it). */
  function openPopout(yt, playing) {
    if (!S.videoId) { setStatus("Load a video first, then pop it out.", true); return false; }
    const at = `${num(yt) ? `&t=${Math.floor(yt)}` : ""}${playing ? "&play=1" : ""}`;
    const w = window.open(`/pitwall-video.html?v=${S.videoId}${at}`, "soma-pitwall-video", "popup,width=1280,height=760");
    if (!w) { setStatus("The browser blocked the pop-out: allow pop-ups for this page, then press Pop out again.", true); return false; }
    S.popup = w;
    return true;
  }

  function drawMode() {
    const shown = S.videoId ? S.mode : "none"; // no video loaded is "No video", whatever mode is saved
    document.body.dataset.mode = shown;
    for (const b of document.querySelectorAll("#pw-modes button")) b.setAttribute("aria-pressed", String(b.dataset.mode === shown));
    $("vid-pop").hidden = S.mode !== "pip";
    placePip();
  }

  function loadVideo(text) {
    const id = parseVideoId(text);
    if (!id) { setStatus("That isn't a YouTube link: paste the address of the video (youtube.com/watch?v=… or youtu.be/…).", true); return; }
    S.videoId = id;
    store(KEYS.video, id);
    S.picker.set(pickerItems());
    drawFollow();
    if (S.mode === "none") { S.mode = "docked"; store(KEYS.mode, "docked"); }
    drawMode();
    if (S.mode === "popout" && S.source) { S.source.load(id, 0); S.source = remoteSource(id); return; }
    void startLocal(0, false); // startLocal shows its own failures
  }

  // ---------- Picture-in-picture: drag and resize, remembered ----------

  function pipBox() {
    const saved = obj(loadStored(KEYS.pip, null)) ?? {};
    const w = numOr(saved.w, 480);
    // First time: bottom left, over conditions and what was said, clear of the standings and the strip.
    return clampBox({ w, x: numOr(saved.x, 16), y: numOr(saved.y, innerHeight - (w * 9 / 16 + 32) - 90) });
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

  function clampBox(b) {
    const w = Math.min(Math.max(b.w, 240), Math.max(240, innerWidth - 16)), h = w * 9 / 16 + 32;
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

  function standingRow(tl, r, ctx) {
    const m = meta(tl, r[C.IDX]), me = r[C.IDX] === tl.me, vs = vsYou(r, ctx.mine);
    const moved = num(m.startPos) && num(r[C.POS]) && r[C.POS] > 0 ? m.startPos - r[C.POS] : null;
    const mv = moved === null ? DASH : moved > 0 ? `<span class="up">▲ ${moved}</span>` : moved < 0 ? `<span class="down">▼ ${-moved}</span>` : DASH;
    const mark = STATE_MARK[r[C.STATE]];
    const best = num(r[C.BEST]) && r[C.BEST] > 0 && r[C.BEST] === ctx.fastest ? `<span class="purple">${lapTime(r[C.BEST])}</span>` : lapTime(r[C.BEST]);
    return `<tr${me ? ' class="me"' : ""}><td>${chip(tl, m.classId, num(r[C.CLASS_POS]) && r[C.CLASS_POS] > 0 ? r[C.CLASS_POS] : DASH)}</td><td class="mv">${mv}</td>`
      + `<td class="no">${esc(m.number)}</td><td class="nm" title="${esc(m.name)}">${esc(m.short)}</td><td class="mk">${mark ? `<span class="mark ${mark[1]}">${mark[0]}</span>` : ""}</td>`
      + `<td>${gapText(r, ctx.mine)}</td><td>${lapTime(r[C.LAST])}</td><td class="vs ${vs.cls}">${vs.text}</td><td>${best}</td>`
      + `<td>${num(r[C.STOPS]) ? r[C.STOPS] : DASH}</td><td class="soma">${somaCell(tl, r[C.IDX], ctx.preds, ctx.recT)}</td></tr>`;
  }

  const STAND_HEAD = `<thead><tr><th>Pos</th><th>+/-</th><th>No.</th><th>Driver</th><th><span class="vh">Pit or off</span></th><th>Gap</th><th>Last lap</th><th>Vs you</th><th>Best</th>`
    + `<th title="Stops made">Stops</th><th title="Soma's predicted stop lap (? = not sure). After a stop: what Soma predicted just before it → the lap it happened">Soma: stop</th></tr></thead>`;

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
        + `<td class="nm">${esc(m.short)}${laps ? ` <small>${laps[1]}</small>` : ""}</td><td class="gap">${me ? "0.0" : signed(r[C.GAP], 1)}</td></tr>`;
    };
    const rows = [...ahead, ...(mine ? [mine] : []), ...behind];
    return `<h2>Relative <small><span class="ahead">Lap ahead</span> <span class="down">Lap down</span></small></h2>`
      + `<table class="rel">${rows.map(row).join("") || `<tr><td>${DASH}</td></tr>`}</table>`;
  }

  const tile = (label, value, cls = "") => `<div class="tile ${cls}"><span>${label}</span><b>${value}</b></div>`;
  function fuelHtml(frame) {
    const m = frame.me ?? {}, plan = obj(m.plan) ?? {}, win = obj(m.window) ?? {};
    const opens = num(win.openLap) && num(win.closeLap) ? `${win.openLap}–${win.closeLap}` : DASH;
    return `<h2>Pit stop and fuel <small>what Soma thinks</small></h2>`
      + `<div class="tiles big">${tile("Pit window", opens, "blue")}${tile("If you pit now", num(m.pitNowPos) ? `P${m.pitNowPos}` : DASH)}</div>`
      + `<div class="tiles">${tile("Fuel", num(m.fuelL) ? `${m.fuelL.toFixed(1)} L` : DASH)}${tile("Per lap", num(m.burnL) ? `${m.burnL.toFixed(2)} L` : DASH)}`
      + `${tile("Spare laps", signed(m.spareLaps, 1), num(m.spareLaps) ? (m.spareLaps >= 0 ? "ok" : "bad") : "")}</div>`
      + `<div class="tiles big">${tile("Fuel laps left", fixed(m.lapsOfFuel, 1))}${tile("Fuel time left", clockText(m.fuelTimeS))}</div>`
      + `<dl class="plan"><dt>Plan</dt><dd>${esc(plan.name ?? DASH)}</dd><dt>Next stop</dt><dd>${num(plan.nextStopLap) ? `Lap ${plan.nextStopLap}` : DASH}</dd>`
      + `<dt>Fill</dt><dd>${num(plan.fillL) ? `${plan.fillL.toFixed(1)} L` : DASH}</dd><dt>Tyres</dt><dd>${esc(plan.tyres ?? DASH)}</dd></dl>`
      + `<p class="stint">${esc(str(m.stint) ?? DASH)}</p>`;
  }

  const WET = ["Unknown", "Dry", "Mostly dry", "Very lightly wet", "Lightly wet", "Moderately wet", "Very wet", "Extremely wet"];
  function condHtml(tl, frame) {
    const w = frame.weather ?? {}, m = frame.me ?? {}, car = meta(tl, tl.me);
    const wet = int(w.wetness) && w.wetness >= 0 && w.wetness < WET.length ? WET[w.wetness] : DASH;
    const rain = num(w.precip) ? (w.precip > 0 ? `Rain ${Math.round(w.precip * 100)}%` : "No rain") : DASH;
    const ir = num(m.irDelta) ? `<b class="${m.irDelta >= 0 ? "ok" : "bad"}">${signed(m.irDelta, 0)}</b>` : `<b>${DASH}</b>`;
    return `<h2>Conditions <small>${esc(rain)}</small></h2><p class="wet ${w.wetness > 1 ? "is-wet" : ""}">${esc(wet)}</p>`
      + `<div class="tiles">${tile("Track", num(w.trackC) ? `${w.trackC.toFixed(1)}°C` : DASH)}${tile("Air", num(w.airC) ? `${w.airC.toFixed(1)}°C` : DASH)}</div>`
      + `<div class="tiles"><div class="tile"><span>Incidents</span><b class="inc">${num(m.incidents) ? m.incidents : DASH}</b></div>`
      + `<div class="tile"><span>iRating</span>${ir}<small>${num(car.irating) ? `from ${car.irating.toLocaleString()}` : ""}</small></div></div>`;
  }

  function saidHtml(tl, recT) {
    const k = indexAtOrBefore(tl.calls, recT);
    const last = k >= 0 ? tl.calls.slice(Math.max(0, k - 7), k + 1).reverse() : [];
    const at = t => clockText(t - (tl.greenS ?? tl.startS));
    const li = (c, i) => `<li class="${c.who}${i === 0 && recT - c.t < 5 ? " now" : ""}"><span class="who">${c.who === "spotter" ? "Spotter" : "Engineer"}</span>`
      + `<time>${at(c.t)}</time><span class="txt">${esc(c.text)}</span></li>`;
    return `<h2>What Soma said</h2><ol class="said">${last.map(li).join("") || `<li class="none">Nothing said yet.</li>`}</ol>`;
  }

  function renderWall(recT) {
    const tl = S.tl, i = Math.max(0, indexAtOrBefore(tl.frames, recT)), frame = tl.frames[i];
    const k = indexAtOrBefore(tl.calls, recT), fresh = k >= 0 && recT - tl.calls[k].t < 5;
    const key = `${i}|${k}|${fresh}`;
    drawCursor(tl, recT);
    if (key === S.lastKey) return;
    S.lastKey = key;
    setHtml($("p-stand"), standingsHtml(tl, frame, recT));
    setHtml($("p-fuel"), fuelHtml(frame));
    setHtml($("p-cond"), condHtml(tl, frame));
    setHtml($("p-rel"), relativeHtml(tl, frame));
    setHtml($("p-said"), saidHtml(tl, recT));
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
    setText($("ck-sess"), tl ? clockText(recT - tl.startS) : DASH);
    setText($("ck-green"), tl && num(tl.greenS) ? clockText(recT - tl.greenS) : DASH);
    setText($("ck-rate"), rateText(rate));
    setText($("pw-play"), playing ? "Pause" : "Play");
    const state = !S.videoId ? "No video: the wall runs on its own clock" : anchor ? `Linked · video ${clockText(videoNow(performance.now()))}` : "Not linked";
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
    setText(link, anchor ? "Unlink" : "Link");
    link.disabled = !anchor && !canLink;
    link.setAttribute("aria-pressed", String(!!anchor));
    const rates = anchor ? S.source.rates : OWN_RATES, now = anchor ? S.source.read.rate : S.own.rate;
    for (const b of document.querySelectorAll("#pw-rates button")) {
      const r = Number(b.dataset.r);
      b.disabled = !rates.includes(r);
      b.setAttribute("aria-pressed", String(r === now));
    }
    $("pw-hint").hidden = !S.videoId || !!anchor;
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

  /** Nudge: the wall moves d seconds against the video. Linked, that moves the point; not linked, the wall's own clock. */
  function nudge(d) {
    const a = linkedAnchor(), now = performance.now();
    if (!S.tl || !num(d)) return;
    if (a) { saveAnchor(S.videoId, a.id, { yt: a.yt, rec: a.rec + d }); return; }
    seekRec(ownNow(now) + d);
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
      dropAnchor(S.videoId, a.id);
      setStatus("Unlinked: the wall stays where it was. Line it up again and press Link.");
    } else {
      const yt = videoNow(now);
      if (!S.tl || !num(yt)) return;
      saveAnchor(S.videoId, S.pickId, { yt, rec: ownNow(now) });
      S.follow = true;
      store(KEYS.follow, true);
      setStatus(`Linked: video ${clockText(yt)} is session ${clockText(ownNow(now) - S.tl.startS)}. Any speed now follows the video.`);
    }
    S.picker.set(pickerItems());
    drawFollow();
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
    if (S.tl && !document.hidden) renderWall(recT);
  }

  function wireBar() {
    $("pw-yt").addEventListener("submit", e => { e.preventDefault(); loadVideo($("pw-url").value); });
    for (const b of document.querySelectorAll("#pw-modes button")) b.addEventListener("click", () => setMode(b.dataset.mode));
    $("vid-dock").addEventListener("click", () => setMode("docked"));
    $("vid-pop").addEventListener("click", () => setMode("popout"));
    $("pw-play").addEventListener("click", togglePlay);
    for (const b of document.querySelectorAll("#pw-rates button")) b.addEventListener("click", () => setRate(Number(b.dataset.r)));
    for (const b of document.querySelectorAll("#pw-nudge button")) b.addEventListener("click", () => nudge(Number(b.dataset.d)));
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
    S.channel = new BroadcastChannel(CHANNEL);
    S.channel.onmessage = onChannel;
    const savedMode = str(loadStored(KEYS.mode, "docked"));
    S.mode = MODES.includes(savedMode) && savedMode !== "popout" ? savedMode : "docked";
    S.follow = loadStored(KEYS.follow, true) !== false;
    S.videoId = parseVideoId(str(loadStored(KEYS.video, null)) ?? "");
    if (S.videoId) $("pw-url").value = `https://www.youtube.com/watch?v=${S.videoId}`;
    wireBar();
    wirePip();
    drawMode();
    drawFollow();
    if (S.videoId && S.mode !== "none") void startLocal(0, false); // startLocal shows its own failures
    void loadSessions(); // loadSessions shows its own failures
    setInterval(tick, 200);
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
