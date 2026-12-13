# DRE's voice commands (reference)

DRE (Digital Race Engineer) is the race engineer app Chris used before Soma. This page lists the voice
commands it supports, so Soma can borrow the good ones. Captured 12-13 (his ask: "make note of them for soma,
some of these are blocked by paywall, haven't dug into what i want"). It's a menu for later, not a plan.

**Source:** read-only from his install (`C:\Program Files (x86)\DRE`). The list is embedded in `DRE.Core.dll`
as `CommandPhrasesRes` (spoken grammar: `[a;b]` = one of, `[x;]` = optional, `{DD:...}` = a driver,
`{LOC:...}` = a word list, `*` = free text) and `CommandCommentRes` (what each one does). 521 commands, 39
categories. The files don't mark which commands are behind DRE's paywall.

## How DRE understands a request

- **One slot for any driver (`{DD}`).** A name, a car number, a place ("P3"), or a relative: ahead or behind
  for position, ahead or behind on track, ahead or behind in class, leader, class leader (`Special_*`). Every
  per-driver question (gap, lap times, iRating, pit stops, tyre age, ...) uses this one slot, so adding a
  question doesn't mean adding a way to name drivers.
- **Split, then match by meaning.** An LLM first splits a compound request into separate commands ("How much
  fuel do I have, and what's my delta to Larsson?" becomes two) and turns pronouns into names. Each part is
  then matched against every command's phrase and description, with a small embedding model (all-MiniLM-L6-v2)
  first and an LLM picking from the shortlist. Exact phrases match directly. The prompts are in `DRE.Core.dll`
  (`Prompt_SplitPhrase`, `Prompt_DecideEmbed`).
- **Speech:** Whisper and Azure speech, with Silero voice detection.

## Ones that stand out for Soma

Claude's picks against the backlog. His to cut or keep.

| DRE command | What it does | Backlog item it feeds |
|---|---|---|
| `DDStatus`, `DDGap`, `DDLastTime`, `DDCompare`, `LastTimeAheadAndBehind` | Who a driver is, the gap to them, their last lap, "am I gaining on X", last laps ahead and behind | **Requests** (12-13), **Line report** |
| `DDStartDeltaTiming` / `StopDeltaTiming` | "Keep me updated on X": lap-by-lap delta to one driver until told to stop | **"Keep me posted on X"** (Driving feedback) |
| `PositionAfterPit` | The place he'd rejoin in after a stop, and who's within 50 m at pit exit | **Pit margin**, road-course **box to defend / undercut** |
| `FuelToEndOkay`, `FuelTargetRateToFinish`, `FuelDoXPitStops` | "Am I good on fuel", the burn per lap needed to finish, "how do we make it a 2-stopper" | **Every call carries its fix** (save X % or box by lap N) |
| `PitStopDuration`, `PitTimeLoss`, `PitStopStrategy` | Next stop's length, time lost in the pits, stops left | **Pit loss**, strategist voice |
| `RatingGainStartPosition`, `DDEstimatedRating` | Which place starts gaining iRating, and the rating at a given place | iRating line calls (built), **Priority reminder** |
| `Performance_SectorDropOff` | Which sectors he's slow in and where the time is | **Sectors** |
| `WeatherRainExpected_When`, `WeatherRainLocation`, `WeatherTrackWetness_If` | When the rain comes, where on the track it's raining, how wet the track is | **Weather** call |
| `DebrisSummary` | Where the debris is | **Slow or stopped car ahead**, **Time until the yellow** |
| `SayAgain`, `ClearTTS`, `StopAlerts`, `InputDisable` / `InputEnable`, `Ignore` | Repeat, stop talking, go quiet, stop/start listening, and "copy" / "thanks" taken silently | **Hold and repeat** |
| `RecognitionBad` / `RecognitionGood` | "You got that wrong": tells it a match was wrong | The voice router, when it exists |
| `NotesAdd` / `NotesRead`, `SetAlarm`, `StartTimer` | Reminders by voice, alarms and timers | **Spot reminders** |

## Categories

Control: Audio, Camera, Car (driving, in-car adjustments, ARB, engine, TC), Pit, Chat, DRE, Driver Admin,
Notes, Sim, Timer, UI (black boxes, delta bar), VR.
Info: Car, DRE, Driver (general, racing), Fuel, Session (drivers, time), Setup, Time, Utterances (the
driver's mood: angry, annoyed, nervous, cheerful ...), Weather (current, delta, start).

## Every command

The first two phrasings of each; 65 have no description in DRE. `GrammarKeys` entries are in-car controls
(often a key DRE presses for him).

| Command | What it does | Said as |
|---|---|---|
| `ABSGrammarKeys` |  | ABS |
| `ActivateChat` | Enables writing a text chat message in the simulator | Activate chat |
| `ActiveResetRunGrammarKeys` | Starts Active Reset timing | Active reset run / Run Active Reset |
| `ActiveResetSaveStartPointGrammarKeys` | Marks the starting point for the Active Reset | Active reset start / Start Active Reset |
| `AdminAdd` | Adds the car # as admin in this server | Admin add {DD:PO} |
| `AdminAddPaceLaps` | Adds pace laps to the current by between 1 and 10 | Admin [extend;increase] [caution;pace] [laps;][ by; with; to;] [1..10] |
| `AdminBlackFlag` | Gives a stop and go black flag to the car number # | Admin black flag {DD:PO} |
| `AdminChat` | Sends an admin chat message to this car/driver (even if chat is disabled) | Admin chat {DD:PO} * |
| `AdminChatAdmin` | Sends a chat message to the race control (all admins see this message) | Admin [chat;message] admin * |
| `AdminChatAll` | Send a chat message to all drivers (even if chat is disabled) | Admin [chat;message] all * |
| `AdminClear` | Clears pending or active black flags, dq's or eol's for a driver | Admin clear {DD:PO} |
| `AdminClearAll` | Clears all pending or active black flags, dq's or eol's | Admin clear all[ cars; drivers;] |
| `AdminClosePits` | Closes the pit entrance | Admin close [pit;pits;pitlane;pit lane] |
| `AdminDisableChat` | Disables chat in this server | Admin disable all chat |
| `AdminDisableChatCar` | Disables chat for a driver | Admin disable chat {DD:PO} |
| `AdminDisqualifyCar` | Disqualifies a driver in this session, but does not remove them from the server | Admin disqualify {DD:PO} |
| `AdminEnableChat` | Enables chat in this server | Admin enable all chat |
| `AdminEnableChatCar` | Enables chat for a driver | Admin enable chat[ for;] {DD:PO} |
| `AdminEndOfLineCar` | Commands a driver to go to the end of the line | Admin end of line[ for;] {DD:PO} |
| `AdminGridSet` | Disables auto-race start when all cars grid, and sets grid timer to N minutes or max of 10 minutes if no N | Admin [extend;set] grid time to [1..10] [minute;minutes] |
| `AdminGridStart` | Sets grid timer to a few seconds before initiating pace car or start lights sequence | Admin [start;end] grid |
| `AdminNextSession` | Advances the session to the next one immediately | Admin advance session |
| `AdminOpenPits` | Opens the pit entrance | Admin open [pit;pits;pitlane;pit lane] |
| `AdminRemove` | Removes the car # from being admin in this server | Admin [remove;cancel] admin {DD:PO} |
| `AdminRemoveCar` | Removes a driver from the hosted server. They are obviously also disqualified. | Admin remove {DD:PO} |
| `AdminRestartDouble` | Restarts green flag using double file (two rows of cars) | Admin restart double |
| `AdminRestartSingle` | Restarts green flag using single file (all cars behind each other in 1 row) | Admin restart single |
| `AdminSetPaceLaps` | Sets the number of pace laps between 1 and 10 | Admin [set;change] pace laps to [1..10] / Admin [set;change][ to;] [1..10] pace laps |
| `AdminSubtractPaceLaps` | Subtracts pace laps to the current by between 1 and 10 | Admin [shorten;decrease] pace laps[ by; with; to;] [1..10] |
| `AdminWaveAroundCar` | Execute the wave around rule for this driver. | Admin wave around {DD:PO} |
| `AdminYellow` | Throws the yellow flag (Full course yellow / safety car procedure) | Admin [throw;wave] yellow flag |
| `AlertsEnable` | Start monitoring for alert events again. Only needs to be called in case you stopped alerts by saying “Stop alerts” previously in this session | Activate alerts / Radio on |
| `AnalyticsEvo` | Switches DRE app view to Evo Analytics | Show DRE [[track ;][evo;evolution][ analytics;] / [evo ;evolution ]analytics][ [graph;stats];] |
| `AnalyticsFuel` | Switches DRE app view to Fuel Analytics | Show DRE fuel[ analytics;][ [graph;stats];] / Show fuel view |
| `AnalyticsLapTimes` | Switches DRE app view to Lap Times Analytics | Show DRE [lap times / [class ;]consistency][ [graph;stats];] |
| `AnalyticsPit` | Switches DRE app view to Pit Analytics | Show DRE [pit;pits;pit lane;pit stop][ [graph;stats];] / Show pit view |
| `AnalyticsTires` | Switches DRE app view to Tires Analytics | Show DRE [tire;tires;tire wear][ [graph;stats];] / Show tire[s;] view |
| `AnalyticsTrack` | Switches DRE app view to Track Analytics | Show DRE [track[ map;][ analytics;] / analytics track[ map;]][ [graph;stats];] |
| `AnalyticsWeather` | Switches DRE app view to Weather Analytics | Show DRE [weather;rain;forecast][ analytics;] / [weather;rain;forecast][ analytics;] [graph;stats] |
| `AudioChannelLast` | Changes simulator radio chat channel to the previous | [{LOC:AltPrevious}] [radio ;]channel |
| `AudioChannelNext` | Changes simulator radio chat channel to the next | Next [radio ;]channel |
| `AudioMicDown` | Turns your default recording input gain down 10% | [Turn ;][{LOC:AltMic}] down / Decrease [{LOC:AltMic}] |
| `AudioMicUp` | Turns your default recording input gain up 10% | [Turn ;][{LOC:AltMic}] up / Increase [{LOC:AltMic}] |
| `AudioMuteChat` | Mutes all simulator voice and chat sound | [{LOC:AltMute}] voice chat |
| `AudioMuteDriver` | Mutes the driver who's currently talking in the simulator | [{LOC:AltMute}] driver |
| `AutoComputeFFBForceGrammarKeys` | Triggers the sim to compute the FFB | Auto compute [FFB;force feedback][ force;] |
| `BlackBoxNextGrammarKeys` | Toggles the next black box after the current one showing | next[ black;] box |
| `BlackBoxPreviousGrammarKeys` | Toggles the previous black box before the current one showing | [previous;last][ black;] box |
| `BoostLevelGrammarKeys` |  | Boost Level |
| `BrakeBiasFineGrammarKeys` | Changes Fine Brake Bias 1 click | fine [brake bias;bias;brake] |
| `BrakeMiscGrammarKeys` | Changes Misc Brake setting 1 click | [misc;miscellaneous] brake / brake [misc;miscellaneous] |
| `Calculator` | Calculates one plus, minus, times, or divided-by operation using exactly two unsigned operands. Classic supports 0 through 999.99 with up to two decimal digits; Neural supports 0 through 999.99999 with up to five. Chains, signs, parentheses, units, and memory are not supported. | [{LOC:CalculatorPrefixes}] [0..999] [{LOC:CalculatorOperators}] [0..999] / [{LOC:CalculatorPrefixes}] [0..999] [{LOC:CalculatorDecimalPoints}] [0..9] [{LOC:CalculatorOperators}] [0..999] |
| `CamCarNextGrammarKeys` | Change camera to next positioned car | [Show ;Camera ;]next car[ Camera;] / next car camera |
| `CamCarPreviousGrammarKeys` | Change camera to previous positioned car | [[Show;Camera;See] ;][{LOC:AltPrevious}] car[ camera;] / [{LOC:AltPrevious}] car camera |
| `CameraActionToggle` | DRE will take over who you watch in replays (and when not in the car). It will use a varieity of inputs like how close racing is going on, if cars are on a quicker lap, and whether the action happens in your class. | [Enable;Activate;Engage;Turn on;Start;Begin;Fire up;Deactivate;End;Disengage;Stop;Turn off;Disable;Shut down] action [camera;cam] / Action [camera;cam] [on;off] |
| `CameraActionToggle_DisablePhrases` |  | [Deactivate;End;Disengage;Stop;Turn off;Disable;Shut down] action [camera;cam] / Action [camera;cam] off |
| `CameraActionToggle_EnablePhrases` |  | [Enable;Activate;Engage;Turn on;Start;Begin;Fire up] action [camera;cam] / Action [camera;cam] on |
| `CameraLive` | Camera replay goes to live, real-time action in the sim | camera live / back to live |
| `CameraNext` | Change camera to next camera group | Next [camera;cam] / Cam[era;] next |
| `CameraNextCar` | Change camera focus to the next car | Cam[era;] next car / Next car cam[era;] |
| `CameraPlayer` | Camera on your car in the sim. If Action camera is enabled it will stop and mention that | [cam[era;];show;see] my car / Focus[ camera; cam;] on me |
| `CameraPrevious` | Change camera to previous camera group | Cam[era;] previous / Previous cam[era;] |
| `CameraPreviousCar` | Change camera focus to the previous car | Camera [last;previous] car / [Last;Previous] car cam[era;] |
| `CamNextGrammarKeys` | Change camera to next camera group | [cam;camera;show] next / next [camera;cam] |
| `CamPlayerGrammarKeys` |  | [camera;show;see] my car / Focus[ camera; cam;] on me |
| `CamPreviousGrammarKeys` | Change camera to previous camera group | [show;camera;see] [{LOC:AltPrevious}] / [{LOC:AltPrevious}] [camera;cam] |
| `CamToolGrammarKeys` | Toggle the camera tool UI | [Show;Open;Display;Toggle] camera tool |
| `CancelAlarm` | Cancels any alarms set | [Cancel;Delete;Stop] alarm |
| `CarBiasDown` | Set car brake bias down 1 click | [Brake ;]Bias [down;rear;back] |
| `CarBiasUp` | Set car brake bias 1 click | [Brake ;]Bias [up;front;forward] |
| `CarBoostLevelGrammarKeys` |  | boost level |
| `CarBoostLevelSet` | Sets the boost level | Set boost level / Boost level set |
| `CarDashPageOneGrammarKeys` |  | dash page[ one;] |
| `CarDashPageTwoGrammarKeys` |  | dash page two |
| `CarDashPageTwoSet` | Sets displaying page 2 on the dashboard | Set dash page two / Dash page two set |
| `CarFARBDown` | Changes Front Anti-Roll Bar down 1 click | Decrease front [arb / [anti ;]roll bar] |
| `CarFARBUp` | Changes Front Anti-Roll Bar up 1 click | Increase front [arb / [anti ;]roll bar] |
| `CarForceGearDown` | Forces the gear down 1 shift in the sim  | Force gear down |
| `CarForceGearUp` | Forces the gear up 1 shift in the sim  | Force gear up |
| `CarFrontWingGrammarKeys` |  | front wing |
| `CarFuelMixDown` | Changes fuel mixture down 1 click | Decrease [{LOC:AltFuel}] [mix;mixture;map] / [{LOC:AltFuel}] [mix;mixture;map] down |
| `CarFuelMixUp` | Changes fuel mixture up 1 click | Increase [{LOC:AltFuel}] [mix;mixture;map] / [{LOC:AltFuel}] [mix;mixture;map] up |
| `CarKillEngine` | Kills the car engine in the sim | [kill;cut;stop] [engine;ignition] / Ignite engine |
| `CarLeftFrontShockGrammarKeys` |  | left front shock |
| `CarLeftRearShockGrammarKeys` |  | left rear shock |
| `CarLeftSpringGrammarKeys` |  | left spring |
| `CarPowerSteeringGrammarKeys` |  | power steering |
| `CarQTapeGrammarKeys` |  | Q Tape |
| `CarRARBDown` | Changes Rear Anti-Roll Bar down 1 click | Decrease rear [arb / [anti ;]roll bar] |
| `CarRARBUp` | Changes Rear Anti-Roll Bar up 1 click | Increase rear [arb / [anti ;]roll bar] |
| `CarRearWingGrammarKeys` |  | rear wing |
| `CarRightFrontShockGrammarKeys` |  | right front shock |
| `CarRightRearShockGrammarKeys` |  | right rear shock |
| `CarRightSpringGrammarKeys` |  | right spring |
| `CarStartEngine` | Starts the car engine in sim | [start;turn on] [engine;ignition] |
| `CarTCOff` | In most cars: Turns traction control off for 5 seconds and automatically puts it back on after. This is handy for turning the car quickly around by allowing for spinning of rear tires. Due to VA having a hard time distinguishing ‘traction control off' and ‘Traction control up', turning Traction control off is the only command using the TC abbreviation. In the following cars, TC off will not automatically turn itself back on: Mercedes AMG GT3, Ford GT GT3 (know other cars? Let me know on hello@thedigitalraceengineer.com) | [Traction;Traction control;TC] [off;toggle] / [Turn off;Toggle] [traction;traction control;TC] |
| `CarTCOn` | Turns on TC if it's not already turned on but if TC has previously been turned off via DRE in this session. DRE assumes TC is turned on at the start of a session, but cannot actually check the condition. | [Traction;Traction control;TC] [on;enable;activate] / [On;Enable;Activate] [traction;traction control;TC] |
| `CarTypesCount` | Return the number of different car types in this session | number of car types / car [types;type] count |
| `ChatCancel` | The chat message is cleared (in case you regret or the text dictation was bad) | [clear;delete;erase;cancel] [chat;write;writing;type;typing] |
| `ChatGoodLuck` | Writes 'Good luck' into the sim chat as a text message | Say good luck |
| `ChatNoProblem` | Writes 'No problem' into the sim chat as a text message | Say no problem |
| `ChatOkay` | Writes 'Okay' into the sim chat as a text message | Say okay |
| `ChatPassLeft` | Writes 'Pass left' into the sim chat as a text message | Say Pass Left |
| `ChatPassRight` | Writes 'Pass right' into the sim chat as a text message | Say Pass Right |
| `ChatPittingIn` | Writes 'Pitting in' into the sim chat as a text message | Say [pit;pitting] in |
| `ChatPittingOut` | Writes 'Pitting out' into the sim chat as a text message | Say [pit;pitting] out |
| `ChatReply` | Replies back to the driver most recently texted you. DRE listens and dictates what you say in the asterix. Eg. “Reply I'm pitting now”. Adds this to the chat in iRacing but does not send it. This way you can cancel sending it if the dictation is off. It's important to NOT have any pauses between “start reply” and your message! | [start;begin] [reply;respond] [to;back;with] * |
| `ChatSorry` | Writes 'Sorry' into the sim chat as a text message | Say sorry |
| `ChatStart` | DRE listens and dictates what you say in the asterix. Eg. “Start typing I'm pitting now”. DRE adds this to the chat in iRacing but does not send it. This way you can cancel sending it if the dictation is off. It's important to NOT have any pauses between “start typing” and your message! | [start;begin] [writing;typing;chat] * |
| `ChatThanks` | Writes 'Thanks' into the sim chat as a text message | Say thanks |
| `ChatYouAreWelcome` | Writes 'You are welcome' into the sim chat as a text message | Say [you're;you are] welcome |
| `ChecklistStart` | Checklist for pre-race check. Call this command to go through the checklist points, which you can define in “checklistPoints” in DRE.ini. After DRE has read out a point, you can answer by saying eg. yes / roger / check / yeah / yes sir / yes ma'am to confirm, or saying no / not yet / skip to skip this part and continue the checklist, or you may cancel the checklist runthrough by saying cancel / abort. | [Run through;Run;Do;Start;Pre race] [checklist;start procedure] |
| `ClassCarCount` | Returns how many are in your class in this session and how many are currently racing outside pits | [drivers;numbers] in class / class [drivers;numbers] |
| `ClassesCount` | Return the number of classes in this session, when it's a hosted session | number of classes / [class;classes] count |
| `ClearTTS` | Immediately stops the current speech output only, without affecting future speech. | [Cancel;Stop] [speaking;current speech] / Stop what you're saying |
| `ConfirmPit` | Call this to confirm with DRE, that you're pitting | I'm [boxing / pitting |
| `ContextCancel` | Cancels the current context/topic | Cancel / Abort |
| `ContextNo` | Sends a contextual no to DRE for the current context/topic | No / Nope |
| `ContextYes` | Sends a contextual yes to DRE for the current context/topic | Yes / Roger |
| `CurrentTime` | Tells you the current time. Change the say-function from {TIME} to {time} if you want the time in 12 hour format instead of 24 hour. | [What's the;What is the] [Time;Clock] / What [clock;time] is it |
| `CustomSectorMarkEndPointGrammarKeys` | Marks the end point of the Custom Sector | Custom Sector end / End custom sector |
| `CustomSectorMarkStartPointGrammarKeys` | Marks the start point of the Custom Sector | Custom Sector start / Start custom sector |
| `DamageReportGrammarKeys` | Trigger the sim to tell you the current damage | Give me a damage [report;status] / [Have I got |
| `DashPage2GrammarKeys` |  | Dash Page Two |
| `DashPageGrammarKeys` |  | Dash Page |
| `DDAverageTime` | Returns the average lap time of yourself or opponents requested. | {DD:PD:Time} average [{LOC:AltLapTime}] / average [{LOC:AltLapTime}] for {DD:PO} |
| `DDBestTime` | Returns the fastest lap time by yourself or opponents requested. | {DD:PD:Time} [{LOC:AltFastest}] [{LOC:AltLapTime}] / [{LOC:AltFastest}] [{LOC:AltLapTime}] for {DD:PO} |
| `DDCameraFocus` | Camera focus on the selected car. If Action camera is enabled it will stop and mention that | [Camera ;Cam ;]focus on {DD:PO} |
| `DDCarMake` | Returns the car model of the driver. This tells you what kind of car the driver is racing. | What {DD:Q:Be} driving / [Which;What][ kind of;] car[ [make;type;model];] [{DD:Q:Do} have |
| `DDCarNumber` | Returns the car number of the car | {DD:PD:NumberHumanized}[ car;] number |
| `DDChat` | Start a new text chat with a driver via a private chat channel. Informs other drivers about your message | [Chat with;Write to] {DD} * |
| `DDClass` | Returns the class of this driver | [{LOC:AltWhich}] class {DD:Q:Be}[ driving; in; racing;] / Class of {DD:PO} |
| `DDClassPosition` | Returns the current class position | {DD:PD:Position} class position / Class position[ for;] {DD:PO} |
| `DDCompare` | Returns a general lap time and pace comparison between this driver and yourself | How's my pace [compared to;against] {DD:PO} / Am I [gaining on |
| `DDCompletedGreenLaps` | Returns the count of laps run during green flag of this car | {DD:PD:Lap:PLU}[ completed;] green laps / Green laps[ completed;][ for;] {DD:PO} |
| `DDDangerous` | Returns any safety concerns about this driver | {DD:Q:Be} dangerous / {DD:Q:Be} a dangerous [driver;racer] |
| `DDDeltaBestTime` | Returns the fastest lap time difference: To others: Best lap times for you vs the other car Yourself: Best lap time vs last lap time | {DD:PD:Time} [{LOC:AltDelta}] [best;fastest;quickest] [lap;{LOC:AltLapTime}] / [My ;Our ;][{LOC:AltDelta}] [best;fastest;quickest] [{LOC:AltLapTime}] |
| `DDDeltaLastFive` | Returns the time difference summed up over the last 5 laps: To others: Your vs the other's averaged 5 last laps Eg. If your deltas to the car in front on track were: L1: +1s, L2: +1s, L3: -2s, L4: -1s, L5: -1s you would hear the delta over the last five laps to be -2 seconds, meaning you drove 2 seconds faster over the last 5 laps | {DD:PD:Time} [{LOC:AltDelta}] [{LOC:AltPrevious}] five [laps;times;lap times] / {DD:PD:Time} [delta average;average delta][ [lap |
| `DDDeltaLastTime` | Returns the previous lap time difference To others: your last vs the other car. Yourself: your last vs. your previous before that. | {DD:PD:Time} [{LOC:AltDelta}] [{LOC:AltPrevious}] [lap;{LOC:AltLapTime}] / [My ;Our ;][{LOC:AltDelta}] [{LOC:AltPrevious}] [{LOC:AltLapTime}] |
| `DDDeltaWave` | Selects delta wave to be heard on a specific car | {DD} delta wave / Delta wave [to;on] {DD:PO} |
| `DDDeltaWaveMode` | Toggles and selects the Delta Wave Opponent Modes | [[{LOC:AltChange};{LOC:AltEnable}] ;][Delta [Signal;Wave] / [Wave;Signal] Delta][ mode;] [to;for;on] {DD:PO} |
| `DDDriverCount` | Returns accumulated number of drivers that have driven this car in this session | {DD:PD:Count} driver count / [number of drivers;driver count][ for;] {DD:PO} |
| `DDEstimatedFinishPosition` | Tells you which class position DRE estimates you to finish in | {DD:PD:Position} finish[ class;] position / [Which position;Where] [does;will] {DD:SP} [end up |
| `DDEstimatedRating` | In official races, this returns the estimated iRating that you will have if finishing in this position. Note this is an estimate that might be up to a few iRatings off. | {DD:PD:Rating} [{LOC:AltEstimated}] [rating;iRating] [for [this;the;{DD:PP:Position}][ current;] position;] / [{LOC:AltEstimated}] [rating;iRating] for {DD:PO} |
| `DDFuelWindow` | Are the opponents in the fuel window? Ask to find out! / - New command to ask for any other driver's fuel window state / - For now, this command logic only returns true when there's less estimated fuel to be filled than the current estimated available space | {DD:Q:Be} in the[ fuel; pit;] window |
| `DDGap` | Returns the gap in time. During practice and qualification, it returns the time delta between best laps. During races, it return the timed gap based on physical distance between your cars taking lap differences into account Yourself: Mentions both the gap ahead and behind you | {DD:PD:Gap} current [gap;interval;distance] / How far {DD:Q:Be} |
| `DDImproving` | Returns where the car has improved, if true | [How ;]{DD:Q:Be} [improving;going faster] / [How ;]{DD:Q:Be} up on {DD:PP:Time} [best;fastest][ time;] |
| `DDIncidentCount` | Returns accumulated number of incidents for this driver in this session | {DD:PD:Incident}[ number of;] incidents |
| `DDJokerCount` | Returns how many joker laps this driver has completed in this session. | {DD:PD:Count} joker count / {DD:PD:Joker:PLU} jokers |
| `DDLap` | Returns the current lap number | {DD:PD:Lap} current lap  / {DD:PD:Lap} lap [number;count] |
| `DDLapsSinceSwap` | Returns accumulated number of laps since this car ahead on track last swapped their drivers | {DD:PD:Lap:PLU} laps since [{LOC:AltPrevious}][ driver;] [swap;change] / Laps since [{LOC:AltPrevious}][ driver;] [swap;change] for {DD:PO} |
| `DDLastTime` | Returns the previous lap time for a given driver | Lap time / {DD:PD:Time} [{LOC:AltPrevious}] [{LOC:AltLapTime}] |
| `DDMark` | Marks the driver so DRE warns you in the following session as you approach this driver on track | [Remember;Driver mark;Mark driver] {DD:PO} |
| `DDMedianTime` | Returns the median lap time of this car from the last 10 laps | {DD:PD:Time} median [{LOC:AltLapTime}] / median [{LOC:AltLapTime}] for {DD:PO} |
| `DDName` | Returns the driver name | [What's the ;]name of {DD:PO} |
| `DDOutlap` | Returns the lap number of which the car exited pits last | {DD:PD:Lap} [current;last;previous] [out lap;outlap] |
| `DDPitLaneLastTime` | Returns how long the last drive through pit lane took, including the stop | {DD:PD:Time} [{LOC:AltPrevious}] [{LOC:AltPitLane}] time |
| `DDPitLaneTotalTime` | Returns accumulated how long the car has been driving in pit lane and stationary in pit stall in this session | {DD:PD:Time} [{LOC:AltTotal}] [{LOC:AltPitLane}] time |
| `DDPitLap` | Returns the lap number that the driver last pitted on | {DD} pit lap / Pit lap[ for;] {DD:PO} |
| `DDPitstallPosition` | After the first pitting in this session, DRE knows where the pit stall of this driver is located relatively to your own. This is useful especially on oval racing for getting track position when returning to the track | {DD:PD:PitStall} [pitstall;pit stall;pit position] |
| `DDPitStops` | Returns how many stops this car has done so far in this session | {DD} pit stops / [What's the ;How many ;]pit stops for {DD:PO} |
| `DDPitStopsDiff` | Returns the difference in number of pit stops comparing your car and the other. If this returns +1, it means the opponent has done 1 more stop than you. | {DD:PD:Stop} [{LOC:AltPitStop}] [diff;difference;comparison] |
| `DDPitStopTime` | Returns how long the last stop in pit stall took | {DD:PD:Time} [{LOC:AltPrevious}] [{LOC:AltPitStop}] time |
| `DDPitStopTotalTime` | Returns accumulated how long the car has been stationary in pit stall in this session | {DD} [{LOC:AltTotal}] [{LOC:AltPitStop}] time |
| `DDPosition` | Returns the current overall position for this driver | [What's ;]{DD:PD:Position} position / What's the position [of;for] {DD:PO} |
| `DDQualClassPosition` | Returns the qualification class position | {DD:PD:Position} [qual;qualify;qualification] class position |
| `DDQualFastestTime` | Return the qualification fastest lap time of this car | {DD:PD:Time} [fastest;best;quickest] [qual;qualify;qualification] [{LOC:AltLapTime}] |
| `DDQualPosition` | Returns the qualification position overall | {DD:PD:Position} [qual;qualify;qualification] position |
| `DDRating` | Returns the iRating for the driver | {DD:PD:Rating} [rating;iRating] / rating [of;for] {DD:PO} |
| `DDSafetyRating` | Returns the Safety Rating of the car | {DD:PD:Rating} safety rating |
| `DDStartDeltaTiming` | Starts reporting the lap time delta to the car, each time you cross the S/F line. New Lap alerts has to be enabled for this delta timing to sound. | [Keep me updated;Update me] on {DD:PO} / [Start;Activate;Begin] delta[ time; timing; lap time;] for {DD:PO} |
| `DDStartPosition` | Returns the starting position of this car in this session | {DD:PD:Position} position at start / [Where |
| `DDStatus` | Returns a general status summary for the driver identified by the who-relative-driver context, such as who is ahead or behind you overall, in class, or on track. You can also identify the driver by name, car number, or position. The response may include the driver's name and position, the gap to that car, their last and best lap times with your deltas, and laps completed in their current stint. | Who's {DD} / Who {DD:Q:Be} |
| `DDStintLaps` | Returns the number of laps completed in its stint | {DD:PD:Lap:PLU} [stint laps / laps stint |
| `DDSwapLap` | Returns the lap of the latest driver swap | {DD:PD:Swap} [last driver swap;driver swap] / {DD:PD:Lap} swap lap |
| `DDTeam` | Returns the team name of the driver | {DD} team name |
| `DDTireCompound` | Tells you the driver's current tire compound. Value spoken is the tire index, and may be 1 = soft, 2 = medium/wet, 3 = hard, 4 = intermediate, 5 = wet, but check the dropdown in iRacing to verify. | {DD:PO} [current tire[ [compound;type;set];] / current [tire ;]compound] |
| `DDTireLaps` | Returns the number of laps completed since the car's last tire change. This value keeps increasing across fuel only pit stops, until the car actually does a tire change | {DD:PD:Lap:PLU} laps on [tire set;tires] / {DD:PD:Tire} tire [laps;age][ completed;] |
| `DDTireLapsLeft` | Tells you an estimate of opponent tire laps remaining until the critical tire wear threshold, or if asking about your own tires, DRE tells you in details about the tire laps left | {DD:PD:Lap:PLU} [laps [left;remaining] [for;in] the tires / tire laps [left;remaining]] |
| `DDTiresLeft` | Tells you how many tire sets the driver have remaining for this session. This uses the player's tire sets available and subtracts the driver's TireCompoundChanged | {DD:PO} [tire;tires;tire sets] [left;remaining] / How many [tire;tires;tire sets] {DD:Q:Do} have [left;remaining] |
| `DDTiresUsed` | Tells you how many tire sets the driver has used in this session | {DD:PO} [tires;tire sets] [usage;used] / How many [tires;tire sets] {DD:Q:Have} used[ up;] |
| `DDTireTotalLaps` | Tells you the total laps the tire with the highest degradation can do, until it reaches the critical tire wear threshold | {DD:PD:Lap:PLU} total tire laps / Total tire laps for {DD:PO} |
| `DDTowed` | Returns if the car has or is taking a tow from outside pits to pitstall | {DD:Q:Have} [towed;taken tow] / {DD:Q:Be} [towing;taking tow] |
| `DDTrackLocation` | Returns approximately where a car is on track, either your own car or any other driver's. Ask where you are, or where any driver is. | Where {DD:Q:Be} /  / Where am I[ on track;] |
| `DDUnmark` | Undo marking the latest driver added to marked drivers, or the one DRE just told you about | [Undo mark;Cancel mark;Unmark] {DD:PO} |
| `DDUtterAngry` | Acknowledges your anger | {DD} just[ fucking;] [drove into me;pushed me off] / {DD} is and will always be stupid |
| `DDUtterAnnoyed` | Acknowledges your annoyance toward the driver | {DD:SPBe} moving under braking / {DD:SPBe} holding me up |
| `DDUtterFearful` | Acknowledges your fear | That was very dangerous from {DD:PO} / We're going to crash [with;into] {DD:PO} |
| `DebrisSummary` | Tells you where debris is currently being reported out on track | Where is the[re;] debris located[ [now;currently];] / Any debris [I should know about;on track] |
| `DebugOutputData` | Mainly for debugging purposes for those who have issues with DRE. This command will generate a Drivers.csv file in your documents folder /The Digital Race Engineer. If asked by the developers of DRE, please forward this file | Generate Drivers List / [Get;Output;Debug] data |
| `DeltaBarAllTimeBestLap` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;] [all time;total;global] [best;fastest] lap |
| `DeltaBarAllTimeOptimalLap` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;] [all time;total;global] [optimal;optimum] lap |
| `DeltaBarAllTimeOptimalSector` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;] [all time;total;global] [optimal;optimum] sector |
| `DeltaBarComparisonLap` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;] comparison lap |
| `DeltaBarComparisonSector` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;] comparison sector |
| `DeltaBarCustomSectorBest` | Switches to the active reset tab, if Delta Reset has run once | Delta custom sector[ best;] / Delta[ best;] custom sector |
| `DeltaBarDoubleTab` | Double presses tab which switches to the second next delta tab in the simulator UI | Delta[ bar; tab;] double Tab / Double tab |
| `DeltaBarHide` | Hides the delta tab in the simulator UI | [Don't show;Hide;Remove] delta [tab;bar] |
| `DeltaBarLastLap` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;] [{LOC:AltPrevious}] lap |
| `DeltaBarOptimalLap` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;][ session;] optimal lap |
| `DeltaBarOptimalSector` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;][ session;] optimal sector |
| `DeltaBarReset` | Reset DRE's understanding of the current Delta Bar to be hidden state. Note: You must switch the delta bar off/hidden and then say this line. DRE will store this across sessions and use this knowledge as offset when traversing the tabs. In case you manually tab without using DRE commands, you need to reset this once again. | [Reset;Clear] delta [tab;bar] / Delta [tab;bar] [reset;clear] |
| `DeltaBarSessionBestLap` | Switches to this delta tab in the simulator UI if Delta Reset has run once | Delta[ bar; tab;][ session;] [best;fastest] lap |
| `DeltaBarSingleTab` | Presses tab which switches to the next delta tab in the simulator UI | Delta[ bar; tab;] Tab / Tab Delta |
| `DeltaWaveModeBestLast` | Toggles and selects the Delta Wave Player Modes | [{LOC:AltChange};{LOC:AltEnable}] [Delta [Signal;Wave] / [Wave;Signal] Delta][ mode;][ to;] [best lap;last lap] |
| `DeltaWaveModeOff` | Disables Delta Waves | [[{LOC:AltChange}] ;][Delta [Signal;Wave] / [Wave;Signal] Delta][ mode;][ to;] off |
| `DiffEntryGrammarKeys` |  | [diff;differential] entry |
| `DiffExitGrammarKeys` |  | [diff;differential] exit |
| `DiffMiddleGrammarKeys` |  | [diff;differential] middle |
| `DiffPreloadGrammarKeys` |  | [diff;differential] preload |
| `DisableFuelCutGrammarKeys` | Disables fuel cut | [Disable;Stop;Deactivate] fuel cut |
| `DREMasterVolumeGrammarKeys` | Adjust the DRE master volume of all speech and signals in 10% increments. The level in Windows Volume Mixer is affected | DRE [master ;][volume;sound;audio][ level;] |
| `DREStatus` | Reports back if DRE has been initialized, and if the sim is properly connected. Ask this command before emailing or posting about issues, as this might reveal what you need to do | [The ;][DRE;Digital Race Engineer] [status;help] / Debug[ the;] [DRE;Digital Race Engineer] |
| `DRSCount` | Tells the number of DRS activations for this session | [DRS;D R S] [count / used |
| `DRSRemaining` | Tells the number of DRS activations left in this session | [DRS;D R S][ activations;][ count;] [left;remaining][[ in;] this session;] |
| `DRSSetGrammarKeys` | Open the DRS (drag reduction system) gap on the rear wing | [Set;Toggle;Engage] [DRS;D R S] / [DRS;D R S] [set;toggle;engage] |
| `DumpBugReportAndRestartDRE` | Creates bug report data to a zip file located in DRE documents folder, then restarts DRE. This command functions as a clean-sweep, start-from-scratch option, if things go haywire with DRE's logic | [Make[ bug;] report;Dump;Report bug][ and;, then] restart DRE |
| `EngineBrakingGrammarKeys` |  | engine [braking;brake] |
| `EnginePowerGrammarKeys` |  | engine [map;mapping;power] |
| `EnterCar` | When in garage, call this to get in the car | [Go;Get] in car / [Start;Go] [driving;racing;drive] |
| `ExitCar` | Takes you out of the car and back to garage in the sim | Get out / [Back;Go] to [base;garage;pitwall] |
| `ExplicitFallback` | Acknowledges in-domain requests that do not have a dedicated DRE command | explicit fallback |
| `FARBGrammarKeys` |  | front [anti roll bar;roll bar;arb;A R B] |
| `FastRepairsLeft` | Tells you how many fast repairs you have taken and have left in this session | Fast [repair;repairs] [left;remain;remaining;used;spent;taken] / [Used;Taken;Spent;Remaining] fast repairs |
| `FCYModeToggleGrammarKeys` | Toggle the FCY mode (full course caution) | [FCY;Full course yellow] mode |
| `FlashLightsGrammarKeys` | Flashes the head lights | [flash;flash head;beam;beam head] [light;lights] |
| `FocusSim` | Brings window focus to the simulator window | Focus[ to; on;] [iRacing;sim;ACC] / [iRacing;sim;ACC][ on; to;] focus |
| `FOVDown` | Decreases FOV | Set [fov;field of view] down / decrease [fov;field of view] |
| `FOVGrammarKeys` |  | FOV / Field of View |
| `FOVUp` | Increases FOV | Set [fov;field of view] up / increase [fov;field of view] |
| `FrontWingGrammarKeys` |  | Front Wing |
| `FuelAverageFuel` | Returns the average fuel usage per lap from the data of the 5 previous laps. If you add kilos or pounds to the sentence, it will convert to that. | Average [lap fuel;fuel lap;{LOC:AltFuel}][ in;][ [{LOC:AltFuelTypes}];] |
| `FuelCalcLaps` | Calculates and reports the estimated fuel required for 1 to 100 laps. This is read-only and does not change the pit fuel target. | [How much ;][{LOC:AltFuel}][ [usage;burn;rate;burn rate];] [for;over;during] [1..100] laps |
| `FuelCalcMinutes` | Returns the estimated fuel used for the specified duration between 1 to 120 minutes | [How much ;][{LOC:AltFuel}][ [usage;burn;rate;burn rate];] [for;over;during] [[1..120] minutes / [a;an;one] hour |
| `FuelCompareTarget` | Reports the last lap fuel consumption comparison to your defined target fuel amount | [Current ;Get ;Compare ;What's the ;My][target [{LOC:AltFuel}] / [{LOC:AltFuel}] target] |
| `FuelCutPositionGrammarKeys` | Sets the fuel cut position | Fuel cut[ position;] |
| `FuelDataReset` | Resets the average lap fuel to 0. Call this in case you have bad average fuel data. The following lap will be the initial average fuel then. | [{LOC:AltFuel}] reset |
| `FuelDoXPitStops` | Tells you how much fuel to save per lap until the end of the session to make it on the specified total number of pit stops | [[How much[ fuel;] should I save;Should I save fuel] to make / How can we [do;achieve]][[ it [on;a]; a;] [1 stop |
| `FuelFill` | Returns how much fuel you need fill up to be able to complete the current session. This is calculated from average lap fuel, best lap time and time left and how much is left in the tank. If you add kilos or pounds to the sentence, it will convert to that. | [How much ;][{LOC:AltFuel}] fill[ in;][ [{LOC:AltFuelTypes}];] / How much [{LOC:AltFuel}] is required to the end |
| `FuelLapsLeft` | Responds both with the current number of laps left with fuel, and specifies the fuel laps left at S/F next time around. It uses average fuel usage per lap and fuel left | [[How many ;][{LOC:AltFuel}] [{LOC:AltLapsLeft}][ in the tank;] / [{LOC:AltLapsLeft}] in the tank |
| `FuelLapsLeftAtSF` | Returns the calculated laps left of fuel calculated from the average fuel usage per lap and fuel left at S/F next time around | [[How many ;][{LOC:AltFuel}] [{LOC:AltLapsLeft}][ in the tank;] / [{LOC:AltLapsLeft}] in the tank |
| `FuelLapsLeftNow` | Returns the calculated laps left of fuel calculated from the average fuel usage per lap and fuel left at this point on track | [[How many ;][{LOC:AltFuel}] [{LOC:AltLapsLeft}][ in the tank;] / [{LOC:AltLapsLeft}] in the tank |
| `FuelLastLap` | Returns the fuel used on the previous lap. If you add kilos or pounds to the sentence, it will convert to that. | [{LOC:AltFuel}][ on;] [{LOC:AltPrevious}] lap[ in;][ [{LOC:AltFuelTypes}];] / [{LOC:AltPrevious}] lap [{LOC:AltFuel}][ in;][ [{LOC:AltFuelTypes}];] |
| `FuelLeft` | Returns how much fuel is left in the tank currently, the current fuel level. If you add kilos or pounds to the sentence, it will convert to that. | [{LOC:AltFuel}] left[ in;][ [{LOC:AltFuelTypes}];] / What's [my;the] fuel [level;amount] |
| `FuelMixtureGrammarKeys` |  | fuel [mix;mixture] |
| `FuelNeeded` | Returns how much fuel, at stop + in the tank currently, is needed to be able to complete the current session. This is calculated from average lap fuel, best lap time and time left. If you add kilos or pounds to the sentence, it will convert to that. | [{LOC:AltFuel}] needed[ in;][ [{LOC:AltFuelTypes}];] |
| `FuelRate` | Returns the fuel rate used per minute. This is calculated by average lap fuel and your best lap time. If you add kilos or pounds to the sentence, it will convert to that. | [{LOC:AltFuel}][ usage; used;][ per;] [minute;burn;rate;burn rate][ in;][ [{LOC:AltFuelTypes}];] |
| `FuelTargetRateToFinish` | Returns the fuel burn per lap that you need to achieve in order to finish the race on this tank of fuel. This number will be considerably low in case you need to do pit stops. The fuel burn will also sometimes be presented as a difference to your last lap usage, so you'll know how much you need to save before achieving this. Value gets updated after each lap. | [Target[ [{LOC:AltFuel}];] / [{LOC:AltFuel}] target][ burn;][ per lap;][ in;][ [{LOC:AltFuelTypes}];] to finish |
| `FuelTargetSet` | Define the target fuel by voice with this command, which can be activated to be reported to you after each lap with the command, Activate target fuel. Changing target amount and fuel unit will change the corresponding values in DRE.ini. You may also change the values directly from DRE.ini instead if you have difficulties hitting your amount via voice. Units can be either our default liter/gallons defined by iRacing, with an additional option to define kilos / pounds). You may include up to 1 decimal for the amount, so eg. “1.4” | Set [{LOC:AltFuel}] target to [0..20][ point [0..9];][ [{LOC:AltFuelTypes}];] |
| `FuelTargetSetToLastLapUsage` | Define the target fuel from the fuel usage of the previous lap with this command, which can be activated to be reported to you after each lap with the command, Activate target fuel. Changing target fuel here will also change the corresponding values in DRE.ini. You may also change the values directly. Units can here only be either in liters or gallons. | set [{LOC:AltFuel}] target [to;like] [{LOC:AltPrevious}] lap[ [{LOC:AltFuel}];][ usage;] |
| `FuelTargetStart` | Starts reporting how far away from your target fuel per lap you are, each time you begin a new lap. You must confirm to start this command, by saying yes or cancel it by saying no | [Start;Activate;Begin] [fuel;fuel burn;gas;gas burn] target / [Start;Activate;Begin] target [fuel;fuel burn;gas;gas burn] |
| `FuelTargetStop` | Stops reporting on your target fuel comparisons | [Stop;Disable;End;Abort;Cancel] [fuel;fuel burn;gas;gas burn] target / [Stop;Disable;End;Abort;Cancel] target [fuel;fuel burn;gas;gas burn] |
| `FuelTimeLeft` | Returns the calculated time left of fuel from the average fuel usage per minute and fuel left | [{LOC:AltFuel}] time left / time left in [the tank;fuel] |
| `FuelToEndOkay` | Tells if you the car has sufficient fuel to make it to the finish of this session | [Am I;Are we] [good;alright] [on;with] fuel / Do [we;I] have enough fuel |
| `GreenWhiteCheckeredLimit` | Maximum number of laps for Green white checkered | [Green white checkered;Green white;GWC] [limit;laps] |
| `Greet` | Acknowledges you and gives a feedback that DRE is running | [Hi;Hello;Good day;What's up;What is up;How's it going;How are you] DRE |
| `HandbrakeGrammarKeys` | Pulls the handbrake | Handbrake |
| `HmdRecenter` | Recenters your HMD Virtual Reality headset | alpha snap / recenter |
| `HYSBoostHoldGrammarKeys` | Hold HYS Boost | [Hold;Enable;Engage][ hybrid;] boost |
| `HYSNOBoostToggleGrammarKeys` | Toggles HYS NO Boost | [Disable;No][ hybrid;] boost |
| `IfInFuelWindow` | Whether you are currently inside the fuel window of the current pit stop strategy. This response includes how much fuel to fill | [[Are we;Am I] in;Is this] the[ fuel;] window / Can I [come in |
| `Ignore` | Simple command to acknowledge user response without any response from DRE | OK / Okay |
| `IncidentLimit` | Returns the number limit to being penalized drive-through penalities and disqualifications in racing sessions. Returns 0 if there are no limits | [What is the ;What's the ;][incident;incidents;offtrack;offtracks] limit / [What is the ;What's the ;][maximum;max] [incident;incidents;offtrack;offtracks][ limit;] |
| `Incidents` | Returns accumulated number of incidents for this car in this session. Tells you both the total incidents the car has and how many of those are offtracks. Other cars offtracks are estimated only | [{LOC:AltWhatIsMy};How many] [offtrack;incidents][ do we have; do I have;] / [[{LOC:AltWhatIsMy}] ;][number of;{LOC:AltTotal}] [offtrack;incidents] |
| `InLapModeToggleGrammarKeys` | Toggles the in-lap mode | In-lap mode |
| `InputDisable` | Use this command if you speak on Teamspeak, Discord or iRacing voice chat, and don't want DRE to listen while you are talking to someone else. Assign a bindData to these commands (needs to be the same for this and “Resume listening”), and use the bindData which you press to speak in either of the VOIP apps. | Suspend listening |
| `InputEnable` | See “Suspend listening” description above | Resume listening |
| `JokersNeeded` | Returns how many joker laps you need to complete in this session. Unless you drive Rally Cross this is probably 0 laps | [Jokers;Joker laps] [required;needed] / [jokers;joker laps][ required; needed;][ in; for;] this session |
| `LastTimeAheadAndBehind` | Always returns the previous lap times of both surrounding cars: the car ahead and the car behind you, for position or on track. This is not a bare singular lap-time request | [Previous;Last] lap[ time[s;];] [[ahead;in front] and behind;around][ me; us;][ on track; in class;] |
| `LaunchRPMGrammarKeys` |  | launch [rpm;control] |
| `LeftFrontShockGrammarKeys` |  | Left Front Shock |
| `LeftRearShockGrammarKeys` |  | Left Rear Shock |
| `LeftSpringGrammarKeys` |  | Left Spring |
| `LogClear` | Cleans the log entries in DRE app Log view | Clear[ [DRE;the];] log |
| `LowFuelAcceptGrammarKeys` | Acknowledge low fuel | Low fuel [accept;acknowledge;dismiss;clear] / [Accept;Acknowledge;Dismiss;Clear] low fuel |
| `MGUDeployModeGrammarKeys` |  | [MGU ;energy ;][deploy[ high;];high deploy][ mode;] |
| `MGUFixedDeployGrammarKeys` |  | [MGU ;energy ;]fixed deploy[ mode;] |
| `MGUOptimizedSpeedGrammarKeys` |  | [ m g u; energy;] optimized speed |
| `MGUReGenGrammarKeys` |  | MGU[ [energy;gain;re-gen];] / energy [gain;re-gen] |
| `MuteListeningWhenBusy` | Toggle muting the mic input when DRE detects you're busy racing (taking corners, battling competitors, etc.) | [Toggle;Turn;enable;disable] mute listening when busy [on;off] / Toggle mute listening when busy |
| `MuteListeningWhenBusy_DisablePhrases` |  | [Toggle;Turn;disable] mute listening when busy off |
| `MuteListeningWhenBusy_EnablePhrases` |  | [Toggle;Turn;enable] mute listening when busy on |
| `MuteListeningWhenBusy_TogglePhrases` |  | Toggle mute listening when busy |
| `NextRaceCarsCount` | In Official Practice sessions, this returns how many currently are registered for the next race. Authenticate with iRacing to enable this command | How many [are;have] [registered;signed up] for the[ next; upcoming;] race |
| `NextRaceStats` | In Official Practice sessions, this returns time in minutes until the next race. Authenticate with iRacing to enable this command | When is the [upcoming ;next ;]race / Time to [the ;]next race |
| `NotesAdd` | Notes down something to recall later. Starts a dictation mode which will save what you say. Everything you say at the asterix will be noted, eg. “Remind me about *(rear wing adjustment)”. / This will automatically be said back to you when you are back in garage and out of the car. / This is useful for when you are reminded of something while driving but can't note it down (or are forgetting stuff easy). / Once you are out of the car, this will be said back. | remind me [about;to] * / [make a note;set a reminder] [to;about] * |
| `NotesClear` | Clears the content of the notes | clear notes |
| `NotesRead` | Reads back when back what is currently in the ‘notes', which you have dictated | [{LOC:AltWhatIsMy};What's in my] notes / Read[ out;] [the;my] notes[ loud;] |
| `NumberOfDrivers` | Tells you how many are currently joined, connected, and on track | Number of drivers / How many drivers[ are there;] |
| `NumberOfDriversConnected` | Tells you how many are currently connected to this server | number of drivers connected / drivers connected count |
| `NumberOfDriversOnTrack` | Tells you how many are currently in their cars | Number of drivers on track |
| `OpenDREDocuments` | Open the documents directory for The Digital Race Engineer in Explorer | [Show;Open] DRE [configuration;config;document;documents;launcher] |
| `OpenDREInstall` | Open the installation directory for The Digital Race Engineer in Explorer | [Open;Show][ DRE;] [install;installation][ folder; directory;] |
| `PauseSim` | Pauses or Resumes the simulator | [Pause;Resume] the sim |
| `PeakBrakeBiasGrammarKeys` | Changes Peak Brake Bias 1 click | peak [brake bias;bias;brake] |
| `Performance_SectorDropOff` | Tells you the sector(s) you're slower than you should be and where time can be gained | Where do I need to be faster / [Where;Which sectors] am I slow |
| `PitCarTireChange` | Changes the tires without pressure adjustments. Change either all, fronts, rears, lefts, rights, or individual tires | Change [all;front;rear;left;right] tires / Change [front left;front right;rear left;rear right] tire |
| `PitFastRepair` | Sets fast repair option to on, to be used in the next pitstop | [Turn on;engage;enable] Fast repair / Fast repair on |
| `PitFastRepairToggle` | Toggles the fast repair option | Toggle Fast repair |
| `PitFuelAddition` | Adds a specific amount of fuel relative to the current fuel level set for the next pit stop. Supports all fuel units (liters, gallons, kilos, pounds). Example: "Add 20 liters of fuel" increases fuel by 20 liters | [[Add;Put in;Give me] additional;Increase] [0..130][ point [0..9];][ [{LOC:AltFuelTypes}];] of fuel |
| `PitFuelAutoNow` | Force DRE to automatically calculate and set the fuel for the next pitstop. DRE will announce the amount calculated. In order for this command to work, you must have driven at least 3 laps in the stint to have enough data for the calculation. | [{LOC:AltFuel}] to [finish;the end] / Auto [fuel;fill] now |
| `PitFuelAutoOnly` | Only fuel happens in the pit stop, and fuel is calculated before being set. DRE will announce the amount calculated. In order for this command to work, you must have driven at least 3 laps in the stint to have enough data for the calculation. | [Auto;Add] [{LOC:AltFuel}] only |
| `PitFuelLapsAddition` | Increases the existing pit fuel target by the fuel required for the specified number of laps. Example: "Add 2 laps of fuel" adds 2 laps worth to the current target. | Add [0..50] lap[s;] of fuel / Add fuel for [0..50] lap[s;] |
| `PitFuelLapsSubtraction` | Removes fuel based on a number of laps relative to the current fuel level. Calculates fuel amount using lap count multiplied by your average fuel consumption per lap. Example: "Remove 1 lap of fuel" decreases fuel by 1 lap worth | [Remove;Subtract;Minus;Take out;Take away;Reduce] [0..50] lap[s;] of fuel / Remove [0..50] [fewer;less] lap[s;] of fuel |
| `PitFuelMaximize` | Sets fuel for the pit stop to the maximum available amount, depending on any fuel tank size limitations | [Set ;][Maximum;Maximize;Max] fuel[ for the next[ pit;] stop;] / Top up [with fuel;the car] |
| `PitFuelNo` | Unchecks fuel box in the sim, so fuel is not added but avoided at the next pit stop | [No;Disable;Turn off;Remove] [{LOC:AltFuel}][ [at;in] the[ pit;] stop;] / Avoid [{LOC:AltFuel}] |
| `PitFuelOnly` | Only fuel is to be filled in the coming stop. Calling this will disable changing tires, tear off, and potential fast repairs | [{LOC:AltFuel}] Only |
| `PitFuelSet` | Sets a specific fuel amount for the next pit stop. When no unit is spoken, DRE uses the simulator's configured fuel unit. For example, "Set fuel to five" sets five liters, gallons, kilos, or pounds depending on the simulator settings. To set fuel by race distance instead, include "lap" or "laps", for example "Set fuel to five laps". Decimals are supported, for example "Set fuel to 14 point 5". | [[Set;Adjust] fuel to;Fill] [0..130][ point [0..9];][ [{LOC:AltFuelTypes}];] |
| `PitFuelSetLaps` | Replaces the pit fuel target with the fuel required for the specified number of laps. Include "lap" or "laps", for example "Set fuel for five laps". Without "lap" or "laps", DRE treats the number as a fuel amount in the simulator's configured fuel unit. | [[Set;Adjust] fuel [to;for] / Fill fuel for |
| `PitFuelSubtraction` | Removes a specific amount of fuel relative to the current fuel level set for the next pit stop. Supports all fuel units (liters, gallons, kilos, pounds). Example: "Remove 10 gallons" or "Minus 5 kilos" decreases fuel by that amount | [Remove;Subtract;Minus;Take out;Take away;Reduce] [0..130][ point [0..9];][ [{LOC:AltFuelTypes}];] of fuel |
| `PitFullService` | The pit crew will do a full pit service: Tires will be changed, max amount of fuel will be added and tear off in the coming stop | Full [service;pit stop] / Change everything[ in the pit stop;] |
| `PitLimiterGrammarKeys` | Toggles the pit speed limiter | [Force;Toggle] pit[ speed;] limiter [on;off] |
| `PitNoFastRepair` | Sets fast repair option to off, so it will not be used | [Turn off;disengage;disable;no] Fast repair / Fast repair off |
| `PitNoService` | Nothing is happening in the coming stop | No Service / Pitstop clear |
| `PitNoTires` | No tires changes at the next pit stop | No [tires;tire change] |
| `PitSpeedLimit` | Returns the pit speed limit in either Km/h or Mph | [Pit;Pitlane] speed[ limit;] |
| `PitStopDuration` | Tells you the estimated pit stop time. You can ask it before or during the pit stop | How long [will the[ next;][ pit;] stop [take;be] / is the[ next;][ pit;] stop] |
| `PitStopStrategy` | Hear the expected number of pit stops for fuel in this session | [What is;What's] [the;our] [pit [plan;strategy] / strategy[ for [the pits;pitting];]] |
| `PitTearOffNo` | Unchecks windshield tear off in the black box | [Uncheck;No] [wind[shield;screen];tear off] |
| `PitTimeLoss` | Tells you the general pit time loss compared to driving by on track, as well as the expected time lost in total for your next pit stop, using the current pit service selections | [What's the ;]Pit [[[time;duration] ;]loss / loss [time;duration]] |
| `PitTireCompoundSet` | Sets the tire compound for the next pit stop. Uses black box navigation to alter the tire compound selector, and requires tire black box to show | [Change;Set][ tires /  tire[ compound;]; compound;] to [soft;prime;primary;first;dry;medium;alternate;alternative;second;wet;rain;hard;third;fourth;fifth;eco;street;semi-slick;slick soft;slick medium;slick hard][s;][ tires;] |
| `PitTirePressureChange` | Change tire pressures on all, grouped or single tires | [Set ;Change ;][left ;right ;][front ;rear ;][tire ;][pressure;pressures] [down;up] [1..5] [click;clicks] |
| `PitTiresOnly` | Only tires happens in the coming stop. Specify specific tires to be changed, with the other tires being toggled off. This is similar to the 'Change tires' command but this will also toggle off the omitted tires | [Change ;][[front;rear;left;right] ;]tires only / [Change ;]only [[front;rear;left;right] ;]tires |
| `PitVirtualEnergySet` | Sets Virtual Energy percentage if available. Converts Virtual Energy percentage to actual fuel liters using the optimal fuel ratio. Example: "Virtual Energy 85" sets fuel to 85% of maximum virtual energy capacity | [[Set;Adjust] ;][Virtual[ ;]Energy;V E] [to ;][0..100][ percent;%;] |
| `PlayerBrakePct` | Returns the percentage that the brake pedal sensor believe your pedal is pressed | [[{LOC:AltWhatIsMy}] ;]brake [percentage;percent;load;pedal] |
| `PlayerBrakeTemperatures` | Returns the current live temperature of each brake | [[{LOC:AltWhatIsMy}] ;What are my ;How are my ;How's my ;][current ;]brake [temperature;temperatures;temp;temps] |
| `PlayerCarState` | Returns the state of your car | [{LOC:AltWhatIsMy}] car state |
| `PlayerClutchPct` | Returns the percentage that the clutch pedal sensor believe your pedal is pressed | [[{LOC:AltWhatIsMy}] ;]clutch [percentage;percent;load;pedal] |
| `PlayerEngineVoltage` | Returns the current engine voltage (v) | [[{LOC:AltWhatIsMy}] ;]engine voltage |
| `PlayerEstimatedRatingNextPos` | In official races, this returns the estimated iRating that you will have if finishing in the position ahead. This will give you an understanding of what's at stake. Note this is an estimate that might be up to a few iRatings off. | [What's the ;][{LOC:AltEstimated}] [rating;iRating] for the [next position;position in front;position ahead] / [{LOC:AltEstimated}] [rating;iRating] [next;ahead;in front] |
| `PlayerFuelPressure` | Returns the current fuel pressure (bar) | [[{LOC:AltWhatIsMy}] ;][{LOC:AltFuel}] pressure |
| `PlayerLapsLeft` | Returns amount of laps left in this session for you. If the session is timed, the laps left is calculated from lap time and time left. | [Session ;][{LOC:AltLapsLeft}] / How many laps [still;to go] |
| `PlayerManifoldPressure` | Returns the current manifold pressure (bar) | [[{LOC:AltWhatIsMy}] ;]manifold pressure |
| `PlayerOilLevel` | Returns the current oil level specified in liters | [[{LOC:AltWhatIsMy}] ;]oil level |
| `PlayerOilPressure` | Returns the current oil pressure (bar) | [[{LOC:AltWhatIsMy}] ;]oil pressure |
| `PlayerOilTemperature` | Returns the current oil temperature (C or F) | [[{LOC:AltWhatIsMy}] ;]oil [temperature;temp] |
| `PlayerOptimalTireCompound` | Learn which tire compound is the fastest currently | What's [the;my;our][ current;] [optimal;target;preferred] tire[ to be on;][ right;][ now;] |
| `PlayerOptimalTireCompoundSpecific` | Ask about a tire compound being the fastest currently | [Is;Are] [soft;prime;primary;dry;medium;alternative;wet;rain;hard][s;][ tires;] [[optimal;best;fastest] /  the [optimal;best;fastest] tire[ to be on;][ now;]] |
| `PlayerPitState` | Returns your car's pit status, such as in the pit lane, in the pit stall or exiting the pits. Does not tell where you are on track. | [{LOC:AltWhatIsMy}] pit state |
| `PlayerPositionAtStart` | Returns the starting position in the race when crossing the S/F on lap 0 (very start) | [{LOC:AltWhatIsMy};What was my;What was the] position at start / Where did we start |
| `PlayerRPM` | Returns your car current RPM | [{LOC:AltWhatIsMy}] [rpm / rounds[ per minute;]] |
| `PlayerSpeed` | Returns your current speed in either Kmh or Mph | [{LOC:AltWhatIsMy}] speed |
| `PlayerSteeringWheelAngle` | Returns the current angle of turning the wheel (degrees) | [[{LOC:AltWhatIsMy}] ;]steering wheel angle |
| `PlayerThrottlePct` | Returns the percentage that the throttle pedal sensor believe your pedal is pressed | [[{LOC:AltWhatIsMy}] ;]throttle [percentage;percent;load;pedal] |
| `PlayerTireCarcassTemperatures` | Returns the current live carcass (core) temperature of each tire | [[{LOC:AltWhatIsMy}] ;What are my ;How are my ;How's my ;][current ;]tire [carcass ;core ;][temperature;temperatures;temp;temps] |
| `PlayerTireChangeQuestion_If` | Learn if you need to pit now for new tires. Accounts for any cross over time and critical tire wear | [Do I need to;Should I] [come in;pit] [to change tires / for [tires |
| `PlayerTireChangeQuestion_When` | Learn when you need to pit for new tires. Accounts for any cross over time and critical tire wear | When [do I need to;should I] [come in;pit] [to change tires / for [tires |
| `PlayerTireCompoundDelta` | Tells you how much faster another tire compound is compared to the current. If you specify the current compound, it will match against the closest by index | [How much [faster;slower] / How [fast;slow]] [is;are][ the;] [soft;prime;primary;dry;medium;alternative;wet;rain;hard][s;][ tires; compound;] |
| `PlayerTirePressures` | Reports current tire pressures for all tires or requested corners | [What are my;{LOC:AltWhatIsMy}] tire [pressure;pressures] / [What are my;{LOC:AltWhatIsMy}] tire [pressure;pressures] [on;at] [the ;][{LOC:left};{LOC:right};{LOC:SC_tires_front};{LOC:SC_rear};{LOC:left} {LOC:SC_tires_front};{LOC:right} {LOC:SC_tires_front};{LOC:left} {LOC:SC_rear};{LOC:right} {LOC:SC_rear};{LOC:SC_tires_front} {LOC:left};{LOC:SC_tires_front} {LOC:right};{LOC:SC_rear} {LOC:left};{LOC:SC_rear} {LOC:right}][; and {LOC:left}; and {LOC:right}; and {LOC:SC_tires_front}; and {LOC:SC_rear}; and {LOC:left} {LOC:SC_tires_front}; and {LOC:right} {LOC:SC_tires_front}; and {LOC:left} {LOC:SC_rear}; and {LOC:right} {LOC:SC_rear}; and {LOC:SC_tires_front} {LOC:left}; and {LOC:SC_tires_front} {LOC:right}; and {LOC:SC_rear} {LOC:left}; and {LOC:SC_rear} {LOC:right}] |
| `PlayerTireSurfaceTemperatures` | Returns the current live surface temperature of each tire | [[{LOC:AltWhatIsMy}] ;What are my ;How are my ;How's my ;][current ;]tire surface [temperature;temperatures;temp;temps] |
| `PlayerTireWearAtLastPitStop` | DRE will respond with the tire wear percentages of each tire as measured in the last pit stop. DRE says 100% when unknown or if you ask before it has measured them in a pit stop. | [[What was ;][[the ;]remaining tire [life;health] / [my ;]tire [life;wear;health]];How much tire life was left] [at the last[ pit;] stop;last time] |
| `PlayerTireWearNow` | DRE will respond with the estimated/predicted tire wear percentages of each tire as of right now. This is a guesstimate only. | [[What is ;][[the ;]remaining tire [life;health] / [my ;]tire [life;wear;health]];How much tire life is left] [[right ;]now;currently] |
| `PlayerWaterLevel` | Returns the current water level (L) | [[{LOC:AltWhatIsMy}] ;]water level |
| `PlayerWaterTemperature` | Returns the current water temperature (C or F) | [[{LOC:AltWhatIsMy}] ;]water [temperature;temp] |
| `PositionAfterPit` | Requires explicit pit, pitting, or pit-exit context. The response tells you the estimated position you return to after a fueling pit stop, and if any drivers for position are within +/-50 meters | Who's [near;around;close to] [me;us] [after [[I;we] pit;pitting] / at [the;pit] exit] |
| `PowerSteeringGrammarKeys` |  | Power Steering |
| `PushToPassOvertakeGrammarKeys` | Engages Push to Pass | [Enable ;Trigger ;Engage ;]push to [pass;overtake] |
| `RadioCheck` | Check if mic input works, as DRE will respond to this | [Radio;Mic] check / Check [radio;mic] |
| `RARBGrammarKeys` |  | rear [anti roll bar;roll bar;arb;A R B] |
| `RatingAverage` | Returns the current average irating in this sessions | [rating;iRating] average / average [rating;iRating] |
| `RatingAverageClass` | Returns the current class average irating in this sessions | [rating;iRating] average class / average [rating;iRating][ [in;in my;in this;in the];] class |
| `RatingGainStartPosition` | Ask DRE which positions will increase your iRating gain in a race. It's possible to ask for this both in practice, quals, and races, to better understand your current performance level. | [Where;When] do [I;we] [increase;gain] [rating;iRating] / [What's;What is] the [rating;iRating] [cut off;threshold;gain][ position;] |
| `RearWingGrammarKeys` |  | Rear Wing |
| `RecognitionBad` | Minimize false positives and let DRE correct its mistakes by telling it that a recognized command was in fact not called by you. Monitor the log for Recognized commands and call this immediately after to increase the confidence level needed to match this command in the future when speaking it | You got that wrong[ DRE;] / That [was not;wasn't] what [was;I] said |
| `RecognitionGood` | Let DRE correct its mistakes by telling it that an unrecognized command was in fact something you said. Monitor the log for Unrecognized commands and call this immediately after to lower the confidence level needed to match this command in the future when speaking it | I did say that / That was[ indeed; in fact;] what I said |
| `ReloadCarTexturesGrammarKeys` | Reloads sim car textures | Reload [car textures;cars;textures;skins;liveries;paints] |
| `ResetCar` | Takes you back to your pit stall. Uses the Drive binding | To pit [lane;stall] / Back to [pit;pits] |
| `RestartDRE` | Restarts DRE to a fresh instance. This command functions as a clean-sweep, start-from-scratch option, if things go haywire with DRE's logic | [Force ;][Reboot;Restart] DRE[ app;][ now;] |
| `RFBrakeAttachedToggleGrammarKeys` | Toggle right-front tire attachment | [right front;front right] brake[ attach[ed;];] |
| `RightFrontShockGrammarKeys` |  | Right Front Shock |
| `RightRearShockGrammarKeys` |  | Right Rear Shock |
| `RightSpringGrammarKeys` |  | Right Spring |
| `SayAgain` | Says the last spoken TTS string again | repeat [please;last;last please;again] / say[ that;] again[ please;] |
| `ScreenshotGrammarKeys` | Takes a screenshot in the sim | [Take;Do;Grab] screenshot |
| `SecondBrakeGrammarKeys` | Secondary brake | Second Brake |
| `SecondClutchGrammarKeys` | Secondary clutch | Second Clutch |
| `SecondDownShiftGrammarKeys` | Secondary gear down shift | Second Down Shift |
| `SecondThrottleGrammarKeys` | Secondary throttle | Second Throttle |
| `SecondUpShiftGrammarKeys` | Secondary gear up shift | Second Up Shift |
| `SectorClear` | Resets all sector data, allowing you to base your actions on fresh data. Can be useful if track evolution rapidly changes or any sector has a race-long obstruction not going away | [Delete;Clear;Reset] [sector data;sector datas;sectors;delta sector;delta sectors] |
| `SendGlobalKeys` | Sends a key combination globally without changing focus. Use this with apps that listen for global hotkeys, such as video recording software, Discord, or overlays | Press keys * |
| `SessionBestTimeClass` | Tells you the fastest lap time done in your class in this session | [Best;Fastest;Quickest][ lap;] timein this class / Class [best;fastest;quickest][ lap;] time |
| `SessionBestTimeOverall` | Tells you the fastest lap time done overall by anyone in this session. If you're in a slower class, you will also hear the class best | [Best;Fastest;Quickest] [overall;session][ lap;] time[ [in this session;on this server];] / [Server;Session] [best;fastest;quickest][ lap;] time |
| `SessionLaps` | Returns the amount of laps to complete in this session . Is 0 when the session is timed | How many laps is this session / session laps |
| `SessionState` | The state of the sim and its connection. Can either be Invalid, GetInCar, Warmup, ParadeLaps, Disconnected, Racing, Checkered, CoolDown | What's the[ current ;] session state |
| `SessionType` | Returns the session type. Eg. Practice, Qualification or Race | What's the[ current ;] session type |
| `SetAlarm` | Reminds you at a specified time up to 24 hours ahead. Use either time format such as 14:18 (spoken '14 18') or 2:18 PM (spoken '2 18 p m') | Set [[an ;]alarm / a [time;timer]] [at;for] [[[00..9] |
| `SetAlarm2` | Reminds you at a specified time up to 24 hours ahead. Use either time format such as 14:18 (spoken '14 18') or 2:18 PM (spoken '2 18 p m') | [[Remind;Notify][ me;];Tell me] [at;when it's] [[[00..9] / [0..23]][ [01..59];] |
| `SetupName` | Returns the subdirectory + filename of your current setup | [[{LOC:AltWhatIsMy}] ;]setup name / [[{LOC:AltWhatIsMy}] ;]current setup |
| `ShowFuelGrammarKeys` | Toggles the fuel black box | fuel / fueling |
| `ShowGraphicsGrammarKeys` | Shows Quick Access in iRacing (the graphics/mirror adjustments black box). Existing graphics and mirror commands still work. | graphics / mirror |
| `ShowGraphicsQuickAccessGrammarKeys` |  | quick access / show quick access |
| `ShowInCarGrammarKeys` | Toggles the in-car changes black box | in-car / brake bias |
| `ShowLastRaceResult` | Like the Get Last Result, but only retrieves your latest race results. | [get;download;see;show;fetch;open;check] [latest;past;{LOC:AltPrevious}] race [result;results;stats] |
| `ShowLastResult` | Finds and shows the result of the last session (may be practice, qual or race session). Note, that the session might not be over yet to which you will see your previously finished session. | [get;download;see;show;fetch;open;check] [latest;past;{LOC:AltPrevious}] [result;results;stats] |
| `ShowLatencyGrammarKeys` | Prints the current latency to the sim chat | [Show;Toggle;Display] latency |
| `ShowPitStopGrammarKeys` | Toggles the pit stop changes black box | pit stop |
| `ShowRadioGrammarKeys` | Toggles the radio black box | radio / communication |
| `ShowRelativeGrammarKeys` | Toggles the relative black box | show [relative;F3;drivers][[ black;] box;] / Go back |
| `ShowStandingsGrammarKeys` | Toggles the standings black box | standings / positions |
| `ShowTimingGrammarKeys` | Toggles the timing black box | stats / lap timing |
| `ShowTireDataGrammarKeys` | Toggles the tire data black box | tire [stats;data;info] |
| `ShowTiresGrammarKeys` | Toggles the tire black box | tires / pit tires |
| `ShowWeatherGrammarKeys` | Toggles the weather black box | weather |
| `Shutdown` | Called automatically when DRE closes. You may call this to stop DRE from running as well. | Shutdown The DRE / Emergency stop |
| `SimDate` | Gives you the date in the simulator | [Sim;Simulation] [date;day] / [{LOC:AltWhich}] [day;date] is it |
| `SimTime` | Gives you the time in the simulator | [What is the ;What's the ;][in-game;in game;Sim;Simulation] [time;clock] / What [time;clock] is it [in-game;in game;in sim;in simulation] |
| `SimulateRaceStart` | Starts a predetermined race simulation during practice | Start race [simulation;sim][ run;] / Simulate race [start;run] |
| `SimulateRaceStop` | Stops race simulation during practice sessions | [Stop;Cancel;End] race [simulation;sim][ run;] / Simulate race [stop;cancel;end] |
| `SoundLouder` | Turns the simulator master volume up 10% | [Turn ;][master;volume;the sim] up / Increase[ sim;] [master;volume] |
| `SoundQuieter` | Turns the simulator master volume down 10% | [Turn ;][master;volume;the sim] down / Decrease[ sim;] [master;volume] |
| `Special_Ahead` |  | [the ;][car;driver] [ahead;in front][ for position;] / [ahead;in front][ for position;] |
| `Special_Behind` |  | [the ;][car;driver] behind[ me;][ for position;] / behind[ for position;] |
| `Special_ClassAhead` |  | [the ;]class [car;driver] [ahead;in front] on track / [the ;][car;driver][ahead;in front] in class |
| `Special_ClassBehind` |  | [the ;]class [car;driver] behind[ us; me;] on track / [the ;][car;driver]behind in class |
| `Special_ClassLead` |  | [the ;]class [leader;leading driver;lead car;leading car] |
| `Special_ClassOnlyAhead` |  | [[the ;][car;driver] ;][ahead;in front] |
| `Special_ClassOnlyBehind` |  | [[the ;][car;driver] ;]behind[ me;] |
| `Special_ClassOnlyLead` |  | leading / the [leading[ [driver;car];];lead car] |
| `Special_OverallLead` |  | leading / the[ overall;] [leader;leading driver;lead car;leading car] |
| `Special_TrackAhead` |  | [the ;][car;driver] [ahead;in front] on track / [ahead;in front] on track |
| `Special_TrackBehind` |  | [the ;][car;driver] behind[ me;] on track / behind on track |
| `SplitNumber` | Gives you the current split number and the total split count. Only useful on race servers. | [{LOC:AltWhich}] split [am I in;are we in;is this] / Split [info;number] |
| `SpotterDown` | Turns down simulator spotter volume | [Turn ;][{LOC:AltSpotterVolume}] down / Decrease [{LOC:AltSpotterVolume}] |
| `SpotterUp` | Turns up the simulator spotter volume | [Turn ;][{LOC:AltSpotterVolume}] up / Increase [{LOC:AltSpotterVolume}] |
| `StartTimer` | Will set a timer for the specified duration. DRE will let you know when time's up. For now, only 1 timer is possible at a time. | Set a timer[ for;] [1..120] [minute;minutes] |
| `StintEndTime` | Returns the expected clock that this stint ends. It can give you both the clock-time in sim and your local real-life clock-time | When [does this stint end / is this stint [over;done;completed]] |
| `StintEstimatedDuration` | Returns the estimated total duration of this current stint. This takes into account the fuel remaining and extrapolates the total duration | Stint [total time;duration] / [Total time;Duration] of this stint |
| `StintTimeElapsed` | Returns how long time has elapsed since starting this stint (exiting the pit stall, or starting the race) | Stint time[ elapsed; gone; passed; done] / [Time;How long] [in;into] this stint |
| `StintTimeRemaining` | Returns the estimated time left of this stint before fuel runs out. This gives you the duration of time you have until your stint ends | Stint time [left;remaining;still] / [Time;How long is] [left;remaining;still] of this stint |
| `StopAlerts` | Mutes DRE from speaking alerts. You can still ask it for information. Disables alert notifications while maintaining other voice interactions | [[Disable;Stop;Silence][ all;];No more] alerts / Leave me alone DRE |
| `StopDeltaTiming` | Stops reporting all lap time deltas. Will automatically be called when you change session (reset). | [Stop;Deactivate;End] delta [timing;time;lap times] |
| `StopTimer` | Cancels the current timer set by 'Set a timer for x minutes' | Cancel[ timer; the; the timer;] countdown |
| `StrengthOfField` | Return the current SOF for the live session | [[What's the;What is the;What is;What's] ;][Strength of field;field strength] / [[What's ;][the;my] ;]current SOF[ [in [this [server;session];the field];];] |
| `TakeScreenshot` | Takes a screenshot | [Take;Do;Grab] screenshot |
| `TelemetryGrammarKeys` | Toggles telemetry logging | [Log ;Toggle ;]telemetry / Telemetry [on;off] |
| `TelemetryMarkGrammarKeys` | Adds a mark to the recording telemetry | Mark telemetry |
| `Thank` | Acknowledges you | [Thanks;Thanks alot;Thank you;Awesome;Nice] DRE |
| `ThrottleShapingGrammarKeys` |  | throttle [shape;shaping] |
| `TimeLeft` | Returns time left of this session. Eg. “3 Hours, 26 Minutes” or “41 seconds” | [Session ;]Time left / Time left [of;of this;of the;in the;in this] session |
| `TimerRemaining` | When you've started a timer using the StartTimer intent, this tells you how much time is left | [What's the remaining time / How much time is left |
| `TipBalanceIssues` | Gives a quick tip on tire pressure adjustments to make in the next pit stop. Ask for example: “Guide me on a loose rear tire” | [Explain;Help with;Help me with;Guide me on;Give a tip about] [a tight;tight;a loose;loose] [front;rear] [end / [tire;tires][ adjustment[s;];]] |
| `TipBalanceOtherIssues` | Gives a quick tip on other adjustments to make in the next pit stop. Ask for example: “Other tight adjustments” | [Explain;Help with;Help me with;Guide me on;Give a tip about] other [tight;loose] [adjustment;adjustments] |
| `TipGeneral` | Gives a general explanation of the topic asked about. Ask for example: “Explain rebound” | [Explain;Help with;Help me with;Guide me on;Give a tip about] [dampers;compression;rebound;cambers;toe;toe in;caster;spring rate;spring rates;A R B;anti roll bars;anti roll bar;roll bar;roll bars;sway bar;sway bars;brake bias;brake balance;ride height;push rod;push rod length;S P O;spring perch;spring perch offset;tire;tire pressure;tire pressures] |
| `TipSpringOffset` | Gives a quick tip on tire pressure adjustments to make in the next pit stop. Ask for example: “Guide me on a loose rear tire adjustment” | [Explain;Help with;Help me with;Guide me on;Give a tip about] [tight;loose] spring offset / [a ;][tight;loose] spring offset |
| `TipSteerIssues` | Gives general guidance on setup changes to perform on your car. Ask for example “Help me with oversteer at corner exit” | [Explain;Help with;Help me with;Guide me on;Give a tip about] [oversteer;understeer][ at;] [entry;corner entry;mid corner;exit;corner exit] |
| `ToggleDisplayReferenceCar` | Toggles displaying the reference car with delta black box in use | Toggle Display Reference Car |
| `ToggleMuteDRE` | Mutes/Unmutes all DRE speech and signals. This makes DRE quiet by silencing its output sound. Controls the DRE master sound output state (mute/unmute) for all DRE  sounds | [Toggle ;][Un;]mute DRE / Toggle DRE [output;master] |
| `ToggleTearOff` | Toggles whether the windshield should do a tear off at the next pit stop | [Tear;Clear;Clean] toggle / toggle tear off |
| `ToggleWipers` | Toggles the windshield wipers on/off | [[Windscreen;Screen;Windshield;Shield] ;][Wiper;Wipers;Wipe] toggle / Toggle [[windscreen;screen;windshield;shield] ;][wiper;wipers;wipe] |
| `TrackLength` | Returns the length of the track in meters or feet. Eg 2350 meters. | What's the[ current ;] track length |
| `TrackState` | Returns the current track state, or rubber state of the track. Eg. “Automated” or “low moderate usage”. Hopefully in the future we can get a real percentage. | What's the[ current ;] track state |
| `TrackType` | Returns the type of race track (road, oval, dirt road, dirt oval, etc.) | What's the[ current ;] track type |
| `TractionControl2GrammarKeys` |  | TC 2 / Traction 2 |
| `TractionControl3GrammarKeys` |  | TC 3 / Traction 3 |
| `TractionControl4GrammarKeys` |  | TC 4 / Traction 4 |
| `TractionControlArmSetGrammarKeys` | Toggles the traction control (TC) | [Arm;Enable;Trigger] [[traction;launch] control;TC] |
| `TractionControlGrammarKeys` |  | TC / Traction |
| `TriggerTearOff` | This clears the vision, either by tearing off on your visor or the screen in the coming stop So it doesn't matter if you're in an open-wheeler or not, you will get a clear vision as soon as possible | [Tear;Clear;Clean] [windscreen;screen;window;view;windshield] / [do;pitstop] tear off |
| `TriggerWipers` | Triggers a single windshield wipe | Wipe [windscreen;screen;window;view;windshield;once] / [Trigger;Windscreen;windshield;Screen;Shield] [wiper;wipers;wipe] |
| `TutorialStart` | Start a verbal short tutorial. It is recommended to execute this first thing | [Start;Begin;Run] Tutorial |
| `TutorialStop` | Stops DRE tutorial | [Stop;Cancel;Abort] Tutorial |
| `UIBoxChange` | Navigates simulator UI Black Boxes in increments: For changing settings in black boxes. Fx. hovering over the fuel amount in the Fuel Tab, say "Increase by 7" to increase the fuel amount 7 steps. The command uses the key | [Increase;Decrease] by [1..10] |
| `UIBoxEnter` | Hits OK in the simulator UI, or DRE sends the chat message in the sim | press [enter;ok;send] / send [it;chat] |
| `UIBoxNavigate` | Navigates the current black box up, down, left or right by a certain amount of pushes in the simulator UI. Fx. In Relative Tab say “Show 5 down” to scroll down the list, or in In-car Adjustments say “Set 3 left” to decrease a setting 3 steps down. Adjusts Black Box settings in increments: For changing settings in black boxes. Fx. hovering over the fuel amount in the Fuel Tab, say "Increase by 7" to increase the fuel amount 7 steps. The command uses key arrows to dial the configurations | [Set;Show] [1..10] [up;down;left;right] / [Set;Show] [up;down;left;right] [1..10] |
| `UIBoxNavigateDown` | Navigates the current black box down in the simulator UI | Set [box;tab] down / Show one down |
| `UIBoxNavigateLeft` | Navigates the current black box left in the simulator UI. “show me” is actually just box left, which scrolls to your time entry in the standings black box in single-car-make sessions. | Set [box;tab] left / Show one left |
| `UIBoxNavigateRight` | Navigates the current black box right in the simulator UI | Set [box;tab] right / Show one right |
| `UIBoxNavigateUp` | Navigates the current black box up in the simulator UI | Set [box;tab] up / Show one up |
| `UIBoxToggle` | Toggles the active button in the black box in the simulator UI | set [okay;toggle] / Toggle [control;box] |
| `UIDashBoxGrammarKeys` | Toggles the Dash Black Box | dash ui / dash box |
| `UIEditGrammarKeys` | Toggles between making the simulator UI editable | [change;toggle;edit] ui / press alt k |
| `UIFPSGrammarKeys` | Toggle FPS meter UI | [Show;Toggle;Display] [frames;FPS;meter;frames ui;fps ui;network] |
| `UIGearGrammarKeys` | Toggles speed, gear, pedals UI box | [Show;Toggle;Display] [gear;gears;gear box;gear ui] |
| `UIMirrorGrammarKeys` | Toggles virtual mirror UI | [Show;Toggle;Display][ virtual;] mirror |
| `UIRadioGrammarKeys` | Toggles radio communication UI | [Show;Toggle;Display] radio [ui;box] |
| `UtterAnnoyed` | Acknowledges your annoyance | Traffic everywhere / The car's not turning |
| `UtterCheerful` | Acknowledges your cheerfulness | [Great;Nice] [job;work] / This is [great;perfect;fantastic] |
| `UtterConfused` | Acknowledges your confusion | I don't know what we are doing / Not sure this is the right tyre |
| `UtterDespair` | Acknowledges your despair | [What;This is] a[ fucking;] joke[, these guys;] / [I ;]got [fucking ;]nothing left |
| `UtterDiscouraged` | Acknowledges your discourage | This tyre doesn't feel great / I don't have much grip |
| `UtterHopeful` | Acknowledges your hope | The tyres are still pretty fresh / Right now I would stay out |
| `UtterNervous` | Acknowledges your nervousness | I have no fucking brakes / I'm struggling |
| `UtterNeutral` | Like talking to a wall | We need to push, man / It's quite windy out there |
| `VideoCaptureGrammarKeys` | Toggles capturing video in the sim | [Toggle;Start;Stop] video [capture;recording] |
| `ViewChat` | Changes the view to Chat in DRE app | Show[ DRE;] chat[ [view;page];] |
| `ViewLog` | Changes the view to Log in DRE app | Show[ DRE;] log[ [view;page];] |
| `VoiceDown` | Turns simulator voice chat volume down | [Turn ;][{LOC:AltVoiceChat}] down / Decrease [{LOC:AltVoiceChat}] |
| `VoiceUp` | Turns simulator voice chat volume up | [Turn ;][{LOC:AltVoiceChat}] up / Increase [{LOC:AltVoiceChat}] |
| `WeatherCurrentAirPressure` | Tells the current air pressure in hectopascal. | [Current ;]Air pressure |
| `WeatherCurrentAirTemp` | Tells current air temperature in degrees | [Current ;]Air [temp;temps;temperature] |
| `WeatherCurrentHumidity` | Tells the current relative humidity in percent. More than 100% will mean foggy conditions. | [Current ;]Humidity |
| `WeatherCurrentSkies` | Tells how the current skies are. | Current [skies;sky] / [Current ;][cloud cover;clouds] |
| `WeatherCurrentStatus` | Tells a weather status of the current weather. It includes air & track temperature, wind strength and direction, and air pressure. | how's the weather / weather [forecast;status;update] |
| `WeatherCurrentStatusShort` | Tells a short weather status containing air & track temperature plus skies only. | how's the weather in [brief;short] / weather [forecast;status;update] in [brief;short] |
| `WeatherCurrentTrackTemp` | Tells current track temperature in degrees, both as an average around the track and specifically at the S/F line | [Current ;]Track [temp;temps;temperature] |
| `WeatherCurrentWindDirection` | Tells current wind direction. This is where the wind comes from. | [Current ;]Wind direction |
| `WeatherCurrentWindStrength` | Tells the current wind strength in unit per second. | [Current ;]Wind [strength;speed] |
| `WeatherDeltaAirPressure` | Tells the difference in air pressure between now and last time you were updated about it. This function is included as an alert for weather alerts, which will trigger if this increases/decrease with 2.5 hectopascal. | [{LOC:AltDelta}] air pressure |
| `WeatherDeltaAirTemp` | Tells the difference in air temp between now and last time you were updated about it. This function is included as an alert for weather alerts, which will trigger if this increases/decrease with 2.5 degrees Celsius. | [{LOC:AltDelta}] air [temp;temperature] |
| `WeatherDeltaHumidity` | Tells the difference in humidity between now and last time you were updated about it. This function is included as an alert for weather alerts, which will trigger if this increases/decreases by 2.5 percent. | [{LOC:AltDelta}] humidity |
| `WeatherDeltaTrackTemp` | Tells the difference in track temp between now and last time you were updated about it. This function is included as an alert for weather alerts, which will trigger if this increases/decrease with 1.5 degrees Celsius. | [{LOC:AltDelta}] track [temp;temperature] |
| `WeatherDeltaWindStrength` | Tells the difference in wind strength between now and last time you were updated about it. This function is included as an alert for weather alerts, which will trigger if this increases/decrease with 4.5 m/s | [{LOC:AltDelta}] wind strength |
| `WeatherRainDuration` | Hear for how long the current precipitation is expected to last | [For ;]how long [will the rain;is the rain supposed to] [last;continue] / Is this rain ever going to end |
| `WeatherRainExpected_If` | Hear if it's going to rain, and if so when it is expected | Will it rain / Is there going to be rain[ soon;] |
| `WeatherRainExpected_When` | Hear when rain is expected to arrive, if any | How soon will it rain / When does the rain start |
| `WeatherRainLocation` | Hear which sectors are affected by precipitation currently | [Where / [Which;What] [sector;section][s;]] is [it raining |
| `WeatherRainStatus_Amount` | Hear how much it's raining currently | [How much [does it rain;rain] / How heavy is the rain |
| `WeatherRainStatus_If` | Hear if it's raining currently, and if so how much the precipitation level is currently | [[Does;Is] it raining;Are there raindrops falling;Is rain coming down;Is the weather rainy;Is there rainfall][ [currently / [right ;]now];] |
| `WeatherReportInSimGrammarKeys` |  | [What's the;Give me] an in-sim weather [report;status] |
| `WeatherStartingAirPressure` | Tells the starting air pressure in hectopascal. | starting air pressure |
| `WeatherStartingAirTemp` | Tells starting air temperature in degrees | starting air [temp;temperature] |
| `WeatherStartingHumidity` | Tells the starting relative humidity in percent. More than 100% will mean foggy conditions. | starting humidity |
| `WeatherStartingSkies` | Tells how the skies were at the beginning of the session. | starting skies |
| `WeatherStartingTrackTemp` | Tells starting track temperature in degrees | starting track [temp;temperature] |
| `WeatherStartingWindDirection` | Tells starting wind direction. This is where the wind comes from. | starting wind direction |
| `WeatherStartingWindStrength` | Tells the starting wind strength in unit per second. | starting wind strength |
| `WeatherTrackWetness_Amount` | Use this to ask for the amount of water standing on the track currently | How [wet;dry] is [it[ on track;];the track] |
| `WeatherTrackWetness_If` | Use this to ask whether there's standing water on the track currently | Is [it a [wet;dry] track / the track [wet;dry]] |
| `WhenIsFuelWindow` | Tells you when you can pit, either by the number of laps still to complete or a confirmation that you're in the current fuel strategy window | [When;Where] is the fuel window / When can I[ come in for the |
| `WMRInputSwitching` | WMR VR headset input switcher. Toggles mouse focus between desktop and in VR | [Switch;Toggle;Change] VR input[ mouse;] / [Switch;Toggle] mouse VR[ input;] |
