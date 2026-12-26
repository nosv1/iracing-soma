// The tiles across the top of the Race briefing and the Debrief (12-25, his: "the race briefing and the debrief page need to start
// matching ... those header panels"): two rows, the same things in the same places, what's expected on one page and what happened on the
// other. Each page makes its own; the words and the weather both use are here. An item is [label, big, small, kind].
const somaTiles = (() => {
  "use strict";
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const lap = s => s == null ? "–" : s >= 60 ? `${Math.floor(s / 60)}:${(s % 60).toFixed(3).padStart(6, "0")}` : s.toFixed(3);
  const points = v => `${v < 0 ? "−" : "+"}${Math.abs(v).toFixed(0)}`;
  const join = parts => parts.filter(Boolean).join(" · ");
  const row = items => `<div class="db-facts">${items.map(([k, v, s, kind]) => `<div><span>${esc(k)}</span><b${kind ? ` class="${kind}"` : ""}>${esc(v)}</b><small>${esc(s ?? "")}</small></div>`).join("")}</div>`;
  // Two rows when they're needed: eleven tiles in one left Sky alone under ten (12-25, his screenshot).
  const rows = (top, rest) => top.length + rest.length > 8 ? row(top) + row(rest) : row([...top, ...rest]);
  // The iRating line, the last place that still gains, in a class of this many.
  const line = (place, of) => place < 1 ? "even a win loses" : place >= of ? "any finish gains" : `P${place} or better gains`;

  // Weather (12-25, his: "weather information throughout on that page"). Wind is named by where it comes from.
  const SKIES = ["Clear", "Partly cloudy", "Mostly cloudy", "Overcast"], POINTS = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];
  const NAMES = { N: "north", NE: "north-east", E: "east", SE: "south-east", S: "south", SW: "south-west", W: "west", NW: "north-west" };
  const point = w => POINTS[Math.round(w.fromDeg / 45) % 8];
  const whole = v => { const r = Math.round(v); return r === 0 ? 0 : r; }; // never "-0"
  const from = w => whole(w.highKmh) === 0 ? "none" : w.shifting ? "from all over" : `from the ${NAMES[point(w)]}`;
  const windText = w => whole(w.kmh) === 0 ? "0" : `${w.shifting ? "~" : point(w)} ${whole(w.kmh)}`;
  function weather(w) {
    const a = whole(w.trackStartC), b = whole(w.trackEndC), low = whole(w.wind.lowKmh), high = whole(w.wind.highKmh), sky = w.skies.map(k => SKIES[k] ?? "Unknown");
    return [
      ["Track temp", a === b ? `${a} °C` : `${a} → ${b} °C`, `air ${whole(w.airC)} °C`],
      ["Wind", `${windText(w.wind)} km/h`, `${from(w.wind)}${low === high ? "" : `, ${low} to ${high}`}`],
      ["Sky", sky.length > 1 ? `${sky[0]} → ${sky[sky.length - 1].toLowerCase()}` : sky[0], `humidity ${whole(w.humidityPercent)} %, ${w.rain ? "rain" : "no rain"}`, "words"],
    ];
  }
  return { rows, lap, points, join, line, weather, whole, from, windText, point };
})();
