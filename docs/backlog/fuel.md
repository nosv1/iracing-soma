# Fuel and laps left

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Every call carries its fix**: short on fuel: save, stop or wait, with the price
- **Box for fuel in practice**: never run dry on track
- **Pace carried across the event**: laps left and fuel from lap one, from practice pace
- **Laps left in timed races**: the leader's recent average, and your own laps when lapped
- **Fuel rate by race type**: litres a lap for lap races, litres a minute for timed
- **Overtime fuel reserve**: ovals, only when cautions are likely
- **Save a stop**: back on the grid once a fuel-save test prices it
- **Strategy math sign-off**: the ? items, together
- **Say the fuel rate**: litres a lap as you drive
- **Save only in the stint that needs it**: Save a stop's saving burn in one stint, not spread
- **Stint length said twice, the window change never**: 17 laps then 26, 5 s apart; no call when it moved

## Full text

### Every call carries its fix

- **Every call carries its fix** (his pinned rule, notes 10-11; he raised it again 12-10 reading the fuel math:
  "a radio call with a problem is useless to me"). Fuel short at the line today says "Short 2 laps on fuel, one
  stop does it": a direction, not a fix. Options to price, in code: **save** (the % per lap needed = short ÷ laps
  left; possible only if it's inside what he's shown he can save at this track, and its lap-time cost), **stop**
  (box by lap N, add X L; cost = pit loss), **wait for a caution** (ovals; a gamble, say so). Say the cheaper
  one: "Short 2 laps: save 4 % a lap, about 0.2 s, or box by lap 30 for 9 L." Needs: measured pit loss, and a
  fuel-save test in practice (normal laps vs lift-and-coast laps: litres saved and seconds lost). Then go
  through every call for the same rule.

### Box for fuel in practice

- **Box for fuel in practice** (12-19, his; strategist; decision: pit this lap or run dry on track). Not about the
  race: practice has no race length, and fuel to the end and short don't come. The point is knowing someone is
  watching the tank, so he never stops on track. The suite, in his order:
  1. **Box this lap:** once he's past pit entry (this lap's chance is gone), if the fuel won't last to his pit box
     the time after next, "box this lap or you run out next lap". The same reach-the-box test as the race's box for
     fuel by distance (12-18), without the "short of the finish" half.
  2. **Box, box:** the existing call, corners before pit entry on the lap he's coming in.
  3. **The service: a full tank, tyres left as they are.** He sets tyres himself (sometimes fuel but no tyres, and
     there are no used sets to go back to). Not built that way: `PitCommands.Set` clears the tyres whenever a plan
     has none, so this needs a third choice, "don't touch the tyres". Full = the tank's capacity less what's in it.

  To check before building: that Box, box and the box call's gates fire in practice, and when the race's box call is
  said now (the line or past pit entry). **Open, his:** the wording; the margin (the race's road 1 L left, a setting since 12-19; ovals 1.1 laps,
  or its own).

### Pace carried across the event

- **Pace carried across the event** (first): each car's typical lap from this event's practice and qualifying (same
  server, same drivers) until it has race laps; then races.db's for drivers raced before. Gives the leader's pace (laps
  left in a timed race: the fuel call from lap one; tonight it waited for lap 3) and the field's (catch, gap, fastest
  behind, box ahead) from the green. He doesn't know the GTPs' pace ahead: Soma takes it from their qualifying.

### Laps left in timed races

- **Laps left in timed races**: the estimate uses the leader's best lap (runs a lap high) and the
  leader's laps, not his (a lap down runs one fewer). Claude's pick: leader's recent average; his
  own laps when lapped. Was his design ([wiki/laps-and-milestones.md](../wiki/laps-and-milestones.md)).

### Fuel rate by race type

- **Fuel rate by race type** (his call, 12-10): L/lap for lap races, L/min for timed races; see
  [wiki/strategy-math.md](../wiki/strategy-math.md), section 1. Small change in `Fuel.cs`; goldens of lap races will
  move slightly.

### Overtime fuel reserve

- **Overtime fuel reserve** (12-09, his, decided that night, not built; notes 12-09 "Late, decided"): only when
  cautions are likely. Caution rate = cautions per green lap so far (Pocono ~1 per 3); each green-white-checkered
  attempt ~3 caution laps + 2 green (measure from Pocono's late cautions); weight each attempt by its chance;
  reserve when the overtime chance passes a threshold (a setting, ~50 %). Up to 3 attempts at Pocono (the
  YAML's `GreenWhiteCheckeredLimit`); 12-13: Overstreet's Pocono strategy was sound until overtime (80 → 87 laps).

### Save a stop

- **Save a stop on the grid** (12-19, his): the grid plan Soma picks when none is saved leaves Save a stop out only
  because its estimate (about a litre a lap saved for a couple of seconds) isn't realistic. It comes back once a
  fuel-save test in practice measures what saving costs in lap time.
- **Save a stop shows "best" on an unmeasured saving** (12-19): mark it unmeasured until a fuel-save test.

### Strategy math sign-off

- **Strategy math sign-off** (12-10, his rule: "if I know the math and agree to it, it's still my plan"):
  [wiki/strategy-math.md](../wiki/strategy-math.md) lists every formula with **?** on Claude's unapproved
  choices. Go through them with him; each answer becomes a setting or a test.

### Say the fuel rate

- **Say the fuel rate** (12-28, his voice note 18:12: "would be cool to announce fuel rate", while short shifting to save
  fuel at Motegi). Open, his: when (each lap, or when it moves), and against what (the plan's rate, the save target).

### Save only in the stint that needs it

- **Save only in the stint that needs it** (12-28, his, Motegi 90 min after practice). Save a stop spreads the saving burn
  over every stint (both at 3.22 L a lap at Motegi). The first stint doesn't need it: 84.8 L at his normal 3.32 L a lap
  runs 25 laps and arrives on the reserve the two-stop plan arrives on. The save goes where the laps run out: stint 2,
  26 laps on 84.8 L, 1 L kept at the flag, is 3.22 L a lap, 2.5 L saved in all. The price changes with it: the 24 s the
  skipped stop is worth spreads over 26 laps, up to about 0.9 s a lap in stint 2 before it stops paying, not 0.46 over all
  51. The briefing should say which stint saves, its burn and its break-even lap, and the live box call the same.
  - **Where it's cheapest** (his, 12-29: "I reckon we can save a whole lap in stint 1 while in traffic"): in traffic the
    lap time is lost anyway, so the save goes there; a whole lap (3.3 L) in stint 1 covers the 2.4 L one stop needs.
  - **On pace or not** (his, 12-29: "I need to know if I'm on pace to save enough or not, so that if I'm not on pace I can
    start pushing to commit to two stop"): a call in stint 1 with Save a stop picked, at the fuel call's spot every few laps
    and when its verdict changes: on pace (saved so far, the burn to keep), behind (the burn needed from here), gone (push,
    two stops; the box call's fill follows). The target: what the box call's fill needs to reach the flag with its reserve.
    **Open, his:** the gone line; his 12-29 test saved about 3 % (3.21 L a lap, 1.77 a minute), 3 % suggested. Until then the
    burn call each lap is his gauge (said in a race with Save a stop his strategy).
  - **Plan B** (his, 12-29: "I prefer full then even with spare, so maybe I throw in a plan B option"; then "after tonight, we
    need to focus on that ... that would make us prepared for the race"): a fallback picked in the briefing with Save a stop.
    When the on-pace call says gone, the live plan switches to it, so stop 1 fills plan B's share (Full, then even with spare:
    the even half and the spare), not a full tank. Today Soma never switches: Save a stop's stop 1 fills to the flag up to the
    tank, the fuel call says "short, one stop does it" leaving the box, and a splash comes at the end (Full tanks, in effect).

### Stint length said twice, the window change never

- **Stint length said twice, the window change never** (12-30, his, ARCA Chicagoland `20261230-191349`: "exiting box said i could pit
  early by 14 laps then never got the call that the pit window changed"). A bug. The log, after the caution stop: 19:44:59 "This stint
  will be 17 laps, no room to box early", 19:45:04 "This stint will be 26 laps, box up to 8 laps early", then nothing about the window
  until "Fuel window open, box by lap 34" at 19:55:48. His 14 laps isn't in those lines: check the recording. To fix: one stint line
  leaving the box, said once the numbers settle, and a call when the window moves (by how much is his call). Test from this recording first.
