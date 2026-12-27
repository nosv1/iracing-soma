# Cars around you

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **The story finished**: how a "catching you" ended
- **Next car ahead, after a pass**: who, the gap, its tyres and fuel, faster or not
- **Slowest car ahead**: skip cars that pitted that lap
- **Overtake threat before a long straight**: a car within 0.4 s: defend, get a good exit
- **Which line is faster, two wide on an oval**: which line to pick, coming up behind a field two wide
- **Three wide that iRacing has stopped calling**: remember which side each car is on
- **Rejoin report**: after a spin: your place, who's ahead and behind
- **Ghost cars**: a car that stops reporting goes in a bin
- **Other cars' flags**: "P5 has the meatball"
- **Familiar driver near him**: "you beat him at Spa"
- **Mini sectors**: true gaps at any moment

Parked:

- **iRating through pit cycles**: places that change only because cars pit

## Full text

### The story finished

- **The story finished** (12-24, his; engineer and strategist). "I don't know if they actually did ever catch me": a "catching you" is
  followed by how it ended, "Smith's on you" or "Smith dropped back" (Claude's words, ?). Names themselves are built (12-24).

### Next car ahead, after a pass

- **Next car ahead, after a pass** (12-08): once a pass holds a few seconds (his number), the new car
  ahead: name, iRating vs his, gap, faster or not (recent laps). Claude's additions, his to cut:
  same lap or lapped; pitted / when (`CarIdxOnPitRoad`, now recorded); raced before (history).
  **His, 12-27 after Road America 12-27 (`20261227-110447`, 180 min, P27 of 60):** "when a new person ends up in front of me, I want to know if they're on
  fresh tires, how much fuel they have ... their last lap, their typical lap ... so I know if I'm supposed to be faster than
  him or not". Any new car ahead, not only after a pass (out of the pits, a pass on him). Soma knows its stops (tyres:
  laps since a stop long enough for them; fuel: laps since its last stop against a full tank, as the pit window math
  guesses it) and its laps (last, typical). Open, his: the words, and when (the straight after it's settled).

### Slowest car ahead

- **Slowest car ahead**: skip cars that pitted that lap (his rule, not built).

### Overtake threat before a long straight

- **Overtake threat before a long straight** (12-18, his; spotter, action; decision: defend the line and get a good exit):
  a car behind within 0.4 s as he comes up to a long straight. The straights are the learned call windows
  (`StraightWindows`, from his clean laps per track, each with its length); "long" is a share of the lap. 0.4 s and the
  length are settings. Wording and the moment (before the corner onto the straight, or at its exit) are his.

### Which line is faster, two wide on an oval

- **Which line is faster, two wide on an oval** (12-25, his: "any way to detect what line is moving faster? Like sometimes we're side by side,
  two wide the whole time, but one line is moving faster"; spotter or engineer, proof; decision: which line to be in). iRacing gives no
  car's lateral place, but the spotter's data says which side a car beside him is on, and two cars that overlap can't be in the same line.
  **Measured 12-25** (Talladega x2, Michigan x2, Nashville, green laps):
  - Speed isn't the problem: position noise is 2 to 5 cm, the line beside him typically differs by 0.7 m/s (2.6 km/h).
  - Who is in which line is: the whole pack sorted into two lines in 25 to 63 % of moments, and then only 19 % of cars within 60 m got one.
  - Averaged over 3 s, a verdict from the cars beside him at 1 m/s or more still holds 5 s later 84 % of the time (97 cases), 10 s later
    82 % (95), a lap later 72 % (78); at 0.6 m/s 79, 72 and 65 %. A coin is 50. Cases within a race aren't all independent.

  So a call can say what the line beside him is doing now ("Outside's moving"), not which line is faster today. **Open, his:** the words,
  how big a difference, how often, and only two wide. Not tested: short tracks, and whether changing lines would have gained him anything.
  Test from the recordings above first.

  **What he wants (12-25; low priority, his: "it'd be wicked, but it's not the priority right now"):** "which line, when the field is side
  by side, is looking fast, especially if I have an option to pick which line". So from behind the field, where nobody is beside him and
  the spotter's side is no help. Claude's idea (?), not tested: split the cars ahead by their overlaps and name a car, not a side
  ("Smith's line is moving"), as he can see where Smith is. Measure first how often the cars ahead split into two lines from there.

### Three wide that iRacing has stopped calling

- **Three wide that iRacing has stopped calling** (12-26, his, Michigan ARCA `20261226-174651`, lap 13: he drifted up into the car on
  his right, that car was pushed into one on the wall, got tapped and took him out). iRacing said "2 right" from 677.5 s, Soma said
  "Two right", then "Car right" at 679.2 s when the car on the wall dropped to about a car length behind him (centres 5.0 m apart).
  It was still overlapping the car beside him; contact came at 680.1 s. Positions along the lap alone can't tell a car on the wall from
  one in his lane behind him, so remember it (his: "we're basically tracking"): a car iRacing has placed on a side (it overlapped him
  alone, or made "2 right") keeps that lane until it can't have it; keep "two right" while it overlaps the car beside him. Live at
  60 Hz, a few comparisons a frame.
  - **Open (his):** the words with the fix in them ("Still two right, hold your line"?), how far back still counts, ovals only or
    road courses too. Car length isn't in iRacing's data: measure it from where iRacing's own calls switch on and off.
  - **To measure first:** how far other cars' positions drift (they come over the network), and how often a car is placed on a side
    and then lost, across the oval recordings.
  - **Proof in the car** (his, 12-26: "might need an in game overlay to prove this is working"): an overlay of the cars near him and
    the lane Soma has each in, live, so he can see it match what's beside him before the call relies on it.

### Rejoin report

- **Rejoin report** (12-13, his, after the Southern National spin; wording waiting on his OK): once he's back up
  to speed after an off, a spin or a stop, the situation. In order: his place ("Down to P7" / "Still P7"); who's
  directly ahead on track ("lapping you" / "lapped car" when on another lap); the car he's chasing (the place
  ahead) only when that's someone else, with its gap and pace against his; who's directly behind on track, gap,
  faster or slower, lapping or lapped. Trigger (from every race recording): up to speed under green, below 0.9
  of pace, 3 s or more lost (a setting), back at 0.9 for 1 s; not after pit road or a caution (pit exits and
  restarts never got up to speed first). Wobbles and traffic lose up to 2.3 s; the 10 real incidents lost 3.2 s
  or more. The 12-13 case at 472 s: "Down to P7. P1 right ahead, lapping you. P6 is 9.9 seconds up the road,
  even pace. Behind, P11, lapped car, 0.6 back, 1.2 a lap slower."

### Ghost cars

- **Ghost cars in a bin** (12-12, his idea): a car not reported for a while goes in a bin every call ignores; it comes
  out when it's reported again. Replaces the per-call `Car.InFrame` checks. The time is a setting; the bin has a cap;
  a server switch resets the clock (compare session numbers too).
- **Ghost cars** (12-12): a car missing from a frame keeps its last state in the session, on track (`Session.cs`,
  "dropped out; not handled yet"). The new calls skip them (`Car.InFrame`); the older ones that scan every car don't.
  His idea: track the time since each car's last report. Note: a server switch resets the clock, so a ghost's last
  time can be later than now.

### Other cars' flags

- **Other cars' flags** (`CarIdxSessionFlags`): "P5 has the meatball", damaged and catchable; may
  explain outlier catches (the 7.4 s one).

### Familiar driver near him

- **Familiar driver near him** (Claude, 12-08): "car ahead is Smith, you beat him at Spa".

### Mini sectors

- **Mini sectors** (12-08): timestamp every car at N points (interpolated between 60 Hz ticks); a
  true gap at any moment. Builds on the on-track order.

### iRating through pit cycles

- **iRating through pit cycles (12-10, his):** every place gained on track now says the iRating available (passes,
  wrecks passed, tows). Places that change because cars pit are less clear: his to work out (say it after the cycle
  settles? only for his own stop?).
