# Domain brief: race strategy

Started 12-11 (the profile's "Becoming the expert" protocol). What Claude knows about race strategy and where it
comes from: sources, facts each with its source and the date checked, his situation, open questions. He feeds it:
anything he hands over goes here, dated. Formulas he signs off live in [Strategy math](wiki/strategy-math.md);
this page is the reading behind them.

## Sources

| Source | What it is | Read 12-11 |
| --- | --- | --- |
| Heilmeier, Graf, Lienkamp 2018, "A Race Simulation for Strategy Decisions in Circuit Motorsports", IEEE ITSC, doi 10.1109/itsc.2018.8570012 | The lap-time model (tyres, fuel, pit stops), deterministic | **Not read**: paywalled; TUM's copy ([mediatum 1462798](https://mediatum.ub.tum.de/node?id=1462798)) blocks automated fetches |
| Heilmeier et al. 2020, [Monte Carlo race simulation](https://www.mdpi.com/2076-3417/10/12/4229/html), Applied Sciences 10(12) 4229 | Adds random events (accidents, failures, cautions, lap and pit spread) | Verbatim to section 3.4; the rest as a summary |
| Heilmeier et al. 2020, [Virtual Strategy Engineer](https://www.mdpi.com/2076-3417/10/21/7805/htm), Applied Sciences 10(21) 7805 | Neural networks decide "pit this lap?" and the compound | Verbatim to section 3.2; the rest as a summary |
| Boettinger, Klotz 2023, [Mastering Nordschleife](https://arxiv.org/abs/2306.16088), arXiv 2306.16088 | GT endurance simulation, reinforcement learning picks pit lap and fuel | Full text (ar5iv), 12-11; figures not read |
| [AI-Assisted Decision Support for F1 Pit-Stop Strategy](https://arxiv.org/pdf/2611.26909), arXiv 2611.26909 | Reinforcement learning and mathematical programming for F1 pit stops | **Not read** (found 12-11) |
| [TUMFTM/race-simulation](https://github.com/TUMFTM/race-simulation) | The group's simulator code, F1 parameter files | Tyre function and Monza 2019 file checked by hand |
| Heilmeier 2022, [dissertation](https://mediatum.ub.tum.de/doc/1647512/1647512.pdf), TUM | The whole line of work in one place | **Not read** (same host blocks fetches) |
| iRacing Official Sporting Code, v2026.03.10 (his upload, 12-13) | The rules for every iRacing race: flags, starts, pits, tows, penalties, incidents. Per-series rules are left to supplementary regulations (1.2.5, 5.3.3.2, 14) and the session's settings (YAML `WeekendOptions`) | Read 12-13: sections 6, 7, 12 and 13 in full; the rest skimmed |
| Rain and wetness tiers (his screenshots of a search summary, 12-20), citing SimHub, RaceLab, a Reddit thread and the iRacing SDK | Precipitation tiers overlays use; `TrackWetness` 0 to 7 with typical tyres | The tables as given; the sources behind them **not read** |

All of it is **Formula 1** (2014–2019 seasons) except the Nordschleife paper (2020 NLS). The method carries over;
the numbers don't.

## Facts

**How the pros model a race** (Monte Carlo paper, eq. 1, verbatim):
`lap time = base + tyre(age, compound) + fuel(lap) + car + driver + grid start + pit in/out lap`, and race time is
their running sum. Run the race thousands of times with random cautions and judge a strategy by the spread of
results.

- **The fastest strategy is often fragile** once random events are in (Monte Carlo paper, summary). A Verstappen
  example: the single-run finish, P5, was only the second most likely (verbatim, race unnamed).
- **Runs needed:** 10,000 per strategy. Average finishing position at 100 runs ±0.31 places, at 10,000 ±0.03
  (summary, race unnamed).
- **Lap spread:** fit a curve per stint, the leftover is a random spread per driver; first 2 laps, pit laps and
  caution laps dropped (verbatim). Soma's clean green laps are the same filter.
- **Caution rates (F1, 2014–2019):** 0 safety cars in 45.5 % of races, 1 in 41.3 %, 2 in 9.9 %, 3+ in 3.3 %
  (summary). F1 only; not his races.

**Tyres** (simulator code, `calc_tire_degradation.py`, checked 12-11): four shapes in tyre age (laps): linear
`k0 + k1·age`, quadratic, cubic, logarithmic `k0 + k1·ln(k2·age + 1)`. Per driver and compound. Monza 2019 uses
linear for everyone (Hamilton 0.063 s a lap on one compound, Verstappen 0.023). Cold tyres +1.0 s on the out lap.
Under caution tyres age at half (virtual safety car) or a quarter (safety car) speed. Their cubic branch for a whole
stint has a bug (uses the quadratic values): don't copy it.

**Fuel** (simulator code, `combustioncar.py` and the Monza file): a straight line, `fuel mass × sensitivity`,
0.027 s per kg at Monza. 110 kg at the start costs about 3.0 s a lap.

**Pit loss** (Monza 2019 file): in-lap loss + out-lap loss + time stopped, with separate values under caution.
Green 2.75 + 17.84 s, under the safety car 1.53 + 8.64 s: **about half**. The Monte Carlo paper's measured
lane losses (2018–19, onboard video, summary): Catalunya 19.0 s green, 7.9 s under the safety car.

**Machine learning strategist** (Virtual Strategy Engineer): trained on 121 races, 131,527 laps (verbatim); the pit
decision scored about 0.59 (F1 score, summary), it learned real strategists' mistakes, and its edge was gone once
cautions were modelled (summary). Not for 21 recordings.

**GT endurance** (Nordschleife paper, full text, verbatim): the same lap-time sum, but per sector: base sector time
less tyre (logarithmic, after Sulsters 2018), fuel (a straight line), traffic and start effects, each scaled per
sector. Stints were limited by fuel, not tyres. NLS early stops carry a mandatory standing time, the last one
doesn't. The reinforcement-learning agent picked only "pit and refuel for 4, 6 or 8 laps" each lap; best found:
8-lap stints and a short last stop. **No numbers** for fuel, tyres, pit loss or Code 60 rates, no validation
figures, no comparison with real teams; the authors say their data was "worse than expected". Its use here: the
sector-level model and the reminder that stop rules (minimum standing times) shape the strategy.

**iRacing:** fuel is reported in litres; the session data gives `DriverCarFuelKgPerLtr` per car (0.750 in his
recordings, checked 12-11). Fuel in kg = litres × that.

**Rain** (his source, 12-20): iRacing's `Precipitation` is 0 to 1. iRacing's own setup calls rain light, moderate or
heavy; overlays (SimHub, RaceLab) map the scale to five tiers: none 0, drizzle 0.01 to 0.15 (little builds up, drying
keeps pace), light 0.16 to 0.35 (the track dampens, slicks still work early), moderate 0.36 to 0.65 (water builds, wets
needed), heavy 0.66 to 1 (puddles, spray, aquaplaning). Soma's rain call uses these since 12-20. His recordings: the
most ever 0.174; the Glen IMSA race 0.168 on laps 1 to 3, drizzle after.

**Track wetness** (same source, SDK `irsdk_TrackWetness`): 0 unknown, 1 dry, 2 mostly dry (slicks), 3 very lightly wet
(slicks, careful off line), 4 lightly wet (the crossover, wets or slicks), 5 moderately wet, 6 very wet, 7 extremely wet
(wets). His levels (12-20) agree: wets from 4, drys at 3 and below.

**GT3 tanks as built** (his, 12-23, pasted from a source online, not named; for other cars' stops, which the session info
doesn't give: it has only his own car's). Litres, before any series cap (`DriverCarMaxFuelPct`, 0.8 at Ricard and the Glen
leagues, so the Merc's 106 runs as 84.8). Checked: the Merc's 106.0 matches iRacing's own `DriverCarFuelMaxLtr` in his
recordings; the rest unchecked.

| Car | L |
| --- | --- |
| Audi R8 LMS EVO II GT3 | 121.1 |
| Lamborghini Huracán GT3 EVO | 120.0 |
| Acura NSX GT3 EVO 22 | 112.1 |
| Ford Mustang GT3 | 110.2 |
| McLaren 720S GT3 EVO | 110.2 |
| Aston Martin Vantage GT3 EVO | 106.0 |
| Mercedes-AMG GT3 2020 | 106.0 |
| Chevrolet Corvette Z06 GT3.R | 104.1 |
| Ferrari 296 GT3 | 104.1 |
| BMW M4 GT3 EVO | 100.0 |
| Porsche 911 GT3 R (992) | 100.0 |

**Pit service by rule, GT3** (his, 12-23, pasted from Gemini: an AI answer, no source behind it; each claim checked against
his recordings where they can be):
- Fill rate the same for every GT3, about 2.5 to 2.6 L/s under the default rules. **Agrees** with his Merc: 2.59 L/s + 1.3 s
  (fuel-only stops, builder 10) and 2.6 L/s at the Glen IMSA race. Other cars unchecked.
- Rules: default fuels then changes tyres; IMSA and DTM at once; NEC at once with a much slower fill (no number yet, his:
  "haven't got the numbers yet"). **Agrees** with iRacing's own list (12-15). It also names GTWC as at once, which iRacing's
  list doesn't: unchecked.
- Four tyres the same for every GT3, about 20 to 25 s. **Agrees** for one after the other (his league stops: about 20 s,
  the 21 s setting). **Disagrees** for at once: his two IMSA stops at the Glen 12-20 took 11.7 s for four (the tyre ticks
  clearing in the frames). His recordings stand: 11.7 s is the default under IMSA rules.

**"Tires after fuel"** (his link, 12-23: [racedata.ai](https://www.racedata.ai/blogposts/iracing-endurance-pit-strategy-tires-after-fuel),
Josef Karaburun, published 2025-03-01, updated 2026-12-05; cites nothing, says nothing of how it measured):
- Rules as iRacing's list: default (and Rookie, NoTC, NoABS) fuel "before tyre service starts"; IMSA, DTM and NEC "at the
  same time"; NEC "the slower Nürburgring fuel pumps", DTM "extra crew for faster tyre changes". No figures for either.
- Default rules, GT3: four tyres "typically adds more than 20 seconds stationary". Agrees with his stops.
- Under the at-once rules tyres "can cost little or no extra time": the free tyres Soma takes since 12-23.
- **When tyres pay:** "Fresh tyres pay off only when the lap-time drop-off… is bigger than the time a tyre change costs":
  a 24 s change over a 40-lap stint needs 0.6 s a lap. That is the rule for his "cheap, not only free" tyres (backlog),
  once Soma has the tyre cost per lap.

## His situation

- **Race goals, in order** (12-10): finish, beat the iRating line, then race time. The iRating line is a
  probability (how likely P8 or better), which is what a simulation answers and a single projection doesn't.
- **Cautions** (his, 12-11): only in league oval races so far, none in official races.
- **Tyre wear in iRacing is unknown** (his, 12-11): only slightly seen in ACC; may differ by car and conditions.
  Nothing here assumes a shape for it.
- **Lap-to-lap spread** (12-11, races.db, clean dry green race laps, each stint's trend taken out): about 0.5 % of a
  lap (Langley 0.11 s on 17.6 s, Tsukuba 0.23 s on 49.4 s, Bugatti 0.45 s on 89.1 s, Lime Rock 0.56 s on 61.3 s).
  Stint trends are positive on short ovals (Langley +0.017 s a lap over 5 stints): fuel burn alone would make them
  negative, so something slows him over a stint, likely tyres (evidence, not proof).
- **Data:** 21 recordings in races.db. Measured so far: fuel per lap by track, the draft effect at Daytona and
  Pocono, pit drive-through per track (23–55 s), box in 1.8 s, launch 2.1 s, ARCA fill rate (see strategy math).
- **His endurance strategy** (12-11): usually max fuel and tyres at each stop, then a splash and dash for the last
  stint, the same as the Nordschleife paper's best plan.
- **GT3 tyres in the league, as its drivers see it** (12-16, his screenshot of the league's Discord; opinion, not
  measured): with sequential stops most tracks are no tyres, because fresh ones don't win back the time in the pits.
  When they do take some it depends on the track; the Glen is hard on the lefts, so left sides there. The 12-15 Glen
  race agrees on no tyres (numbers in the [backlog](backlog.md), "Did they take tyres"), and his own lefts wore most.
- **Next event:** VIR 4 h team race, 12-18/19 (stints, driver swaps, refuelling).

## Open questions

1. **Does tyre wear show in iRacing lap times, and how?** Per car and conditions. Within one stint fuel burn and
   any tyre wear both change every lap, so one stint can't tell them apart: it takes stints with different fuel
   loads, or a tyre change without fuel. His idea (12-11): a long and a short stint, both on fresh tyres; the
   draft is "Fuel and tyre test" in the [backlog](backlog.md). Budget practice time.
2. **Lap time per kg of fuel**, per car. Same test as 1.
3. **Pit loss under caution** in his races: league ovals are the only source so far. How to test is open (his,
   12-11): he doesn't know the caution procedures of other races yet.
4. **Caution rates** for his series: from his recordings, or iRacing's results data (whether it has caution counts
   is unchecked). Skipped for now (his, 12-11).
5. **The 2018 paper and the dissertation:** the tyre and fuel fitting method and validation numbers. TUM's copy is
   the only free one (Semantic Scholar, OpenAlex, 12-11) and it's behind TUM's network for him too. Options: email
   the author (Alexander Heilmeier, TUM FTM) or IEEE Xplore. Not blocking: the code has the formulas. Skipped
   (his, 12-11).
6. **The VIR 4 h rules:** minimum stop times, refuel rate for the car, driver swap time, fuel per stint. The
   Nordschleife paper (read 12-11) had none of this; the event's own rules and a practice stop will. Later tonight
   (his, 12-11).

## Data to collect (12-12, his ask: endurance and oval races, "not tonight")

For his open questions: does following pay (draft, dirty air) by track; tyre and pace falloff as a stint goes; pit
windows against other cars (undercut, defend); predicting other drivers' pace and strategies. Found by web search
12-12; **no file below has been opened or parsed yet**: check each before building on it.

| Source | What's in it | Answers | Access |
| --- | --- | --- | --- |
| **iRacing Data API** ([wrapper docs](https://adrianjsclark.github.io/aydsko-iracingdata/api/Aydsko.iRacingData.Results.SubsessionLap.html), [Python wrapper](https://github.com/jasondilworth56/iracingdataapi)) | Every lap of every driver in any official race (`result_lap_data(subsession_id, cust_id)`), with lap flags: invalid, discontinuity, driver change, first lap; a lap chart model too | All four, **in iRacing itself** (same tyre and draft model): falloff by stint, following vs alone, pit cycles, other drivers' pace, for races he wasn't in (Daytona 24, Petit Le Mans, every oval series) | His iRacing login; free. Per driver per race, so a whole field is one call per car. Exact endpoints unverified (third-party docs) |
| **IMSA timing archive** ([Road America 2025 race time cards](https://imsa.results.alkamelcloud.com/Results/25_2025/16_Road%20America/01_IMSA%20WeatherTech%20SportsCar%20Championship/202508031310_Race/23_Time%20Cards_Race.PDF)) | "Time Cards" PDF per session: every car's every lap, three sectors, speed, pit laps marked "P"; folders by year / event / session since at least 2024 | Real endurance and GT: falloff per stint (laps since "P"), pit cycles and undercuts in multi-class traffic | Free PDFs; needs a PDF parser. A CSV export unconfirmed |
| **FIA WEC timing archive** ([Le Mans 2026 qualifying analysis](https://fiawec.alkamelsystems.com/Results/15_2026/03_LE%20MANS/657_FIA%20WEC/202606101930_Qualifying%20HYPERCAR/23_AnalysisEnduranceWithSections_Qualifying%20HYPERCAR.PDF)) | Same provider (Al Kamel): per-lap analysis with sections; race files assumed to follow the same path pattern | Le Mans, Spa, Fuji: long stints, driver swaps, GT3 (LMGT3) | Free PDFs; race files unverified |
| **TracingInsights F1** ([dataset](https://www.mintlify.com/TracingInsights/RaceData)) | CC0, lap_times.csv (616,742 laps), pit_stops.csv (22,146 stops); tyre compound and age | The method for falloff and undercut, on clean data, before the messier sources | Free CSV, GitHub |
| **NASCAR** ([Sportradar](https://developer.sportradar.com/racing/docs/nascar-ig-historical-data), [nascaR.data](https://ftp.fau.de/cran/web/packages/nascaR.data/readme/README.html), [Racing-Reference pit stops](https://www.racing-reference.info/pitstops/2025-30/W), [loop data seasons](https://tobychristie.com/loop-data-2021-nascar-cup-series/)) | Sportradar: lap by lap for Cup, Xfinity and Trucks since 2012 (paid, licensed). nascaR.data: results (lap data unclear). Racing-Reference: pit stops per race (some races "not available"). Loop data: season summaries | Ovals: pit strategy, cautions; per-lap falloff only from Sportradar | Lap by lap is paid; NASCAR's own live feed is undocumented (terms unchecked) |
| **Drafting aerodynamics** (SAE [710213](https://saemobilus.sae.org/papers/aerodynamics-race-cars-drafting-passing-situations-710213), 1971; [2008-01-2990](https://saemobilus.sae.org/content/2008-01-2990), wind tunnel wake) | Drag on following cars by spacing; a "drag bubble" at some spacings (secondhand) | Why following helps or hurts; no lap-time numbers | Paywalled |

**Claude's pick:** the iRacing Data API first: it's the sim he races, it covers ovals and endurance, and lap flags mark
the laps to drop. Then IMSA time cards for real-world endurance pit cycles. His own recordings already hold the draft
data for his races (races.db: gaps at the line, fuel per lap; 12-10's fuel report) and keep growing.

