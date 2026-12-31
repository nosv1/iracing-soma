# Voice and talking back

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Requests**: you ask, Soma answers
- **Requests you build**: your phrase, what it's about, the pieces Soma tells you
- **DRE's voice commands as a menu**: 521 to pick from
- **"Keep me posted on X"**: a watch list by voice
- **Chat out of the seat**: talk strategy before a race
- **Render ahead**: the lines still made at the last moment
- **Voices**: speed per voice, Australian, personalities
- **Voice notes**: what you said, as text, live and in the debrief
- **A pip while a call plays**: no pip after the key while Soma talks

Parked:

- **Hold and repeat**: a button while you're in voice chat

## Full text

### Requests

- **Requests** (12-13, his, maybe today): he asks, Soma answers: car ahead, race update, best lap, and more.
  The rejoin report is the race update said on its own.
  - **Hearing him first (12-27, his):** "If DRE is the standard, we need to be extremely better than it"; mishearing and
    repeating himself is what he minds most. Step one, built on `claude/question-clips`: a question key on the wheel (one
    button or several together, set on the page) records clips with the race, no answers; the human test Question clips.
    Next: run them through Whisper, count words and names right and the time each took, then his question list.
  - **Run 1 (12-27, ARCA Michigan, 7 clips), [voice-trials.md](../voice-trials.md):** Whisper small, primed with the update
    words and the drivers, heard 6 of 7 in 0.95 s each; "fuel" heard "dual" by every model. Next: the live version (hold
    the key, Soma answers aloud), small primed, his own words in the prime and the matching.
  - **"Pace difference behind" (his, 12-27):** "what the lap time difference was, basically, whether or not he was catching
    me" (he was). The pace call for the car right behind, said now without its news filter: "P10 is faster than you by
    0.7 seconds a lap. They'll catch you in 4 laps", or the slower wording. Gap behind, car behind and laps left: to design.
  - **When a spoken answer is said (his, 12-27):** not at once. "It's a question, wait for the answer, get the answer":
    the reply is rendered ahead and said in the next call window, as the other engineer calls are (the scheduler's unused
    "When asked" moment). Priming from Soma's own call catalog plus the session's drivers (Claude's, his OK in spirit:
    "having a primed list makes sense").
  - **Laps to the fuel window, laps to must pit (his, 12-28):** "we need laps till fuel window opens and laps till must
    pit"; laps till tyres isn't needed ("usually those come with the fuel window"). An answer when asked, not a planned
    call ("this will come from a driver request ... now we have the ability to request information from Soma"). The race
    milestones already say how much race is left. The numbers exist: the fuel window call's "opens" and "box by" laps
    (`FuelWindowWatch`, strategy-math §11). The same ask as the Glen debrief's D5 ("how many laps left, or are we taking
    tires next stop") and its note on reminders 10, 5, 3, 1 laps before the stop. Open, his: the words he'll use, and
    whether the answer adds the tyres the next stop takes (D5's second question).
  - **Live, his design (12-30):** "I can prefix a note with a prefix word, note (or some other more unique sounding word)";
    "If there's no call waiting, maybe at once, I'm leaning towards at the call window. But I also know that some requests might
    be more urgent than that, so I'm not sure yet. We can start with immediate responses as soon as it gets it. Or we might
    switch over to at call windows if I start getting mad or not listening enough during corners."
  - **Built (12-30, `claude/whisper-live`, not merged):** Whisper in Soma (Whisper.net, small.en at 8 bits, `voices/`, downloaded once on
    the first start), on its own below-normal thread on the same last cores as Kokoro, primed per session (his phrases first,
    the note word, the words of his mishearings, makes, drivers as Soma says them, numbers). A clip starting with the note word
    (a setting, "note") is a note: in What Soma said, the log and a .txt beside the clip, never answered. Otherwise the known
    mishearings ("dual" for fuel, "paste", "Carbine", "Labs", "Get behind", "Race up there") are put right and his request
    matched. Its answer is a call with its own row on the panel, **Answers to your requests**: When asked (at once, his
    default) or Call window (rendered while it waits; at his next line if no window opens); worked out from the race as it's
    said. No match: **Say again**, its own row, on by default. His Michigan seven, through Soma's path: all heard and matched,
    about 3 s a clip on 2 threads with iRacing closed (voice-trials.md, run 2). Human test: Asking aloud.
  - **Open:** the time from key to answer with the sim live (the test); at once or the call window, after a race of it (his);
    what's said with no session ("No session yet.", Claude's); the mishearings as a list he edits on the page (one list in
    `Hearing.cs` for now); car behind, pace difference behind and laps left as starting requests (his words; the pieces exist).

### Requests you build

- **Requests you build** (12-28, his: "the user can input their own words to get an expected call ... those defined user
  requests can already get sent to Whisper as primed words"; then "there needs to be a way for the user to pick these
  calls ... I say car ahead ... Soma has the information for their typical lap, their last lap time, their last pit stop").
  Found first: the word matching sent "gap behind" to the gap ahead (his: "kinda silly of us"), and words like "front",
  "pit", "where" would catch other questions as the list grew. Mockup: https://claude.ai/artifact/RBTJ6fNHrDhtzx6MGF1Kec
  - **The Ask tab, his:** its own tab. A request is his phrases, what it's about (the car ahead, the car behind, a car by
    name, number or model, him, the race) and the pieces Soma tells him, ticked, said in the order ticked; its answer from
    the race now and about how long it takes to say (amber over 6 s). New request, delete, back to the starting ones.
  - **Pieces from the code, his ("generate it from the code ... new calls without having to wire anything up. It's just
    looking up"):** one list in Soma.Core, an entry per piece: its subject, its label, how it's worked out, how it's said.
    The Ask tab, the matching and Whisper's prime read that list; a new piece is one entry. Not found by reflection
    (CODING.md rule 8). A test answers every piece from a recording.
  - **Pieces, checked against the code 12-28:** ready: a car's name and place, gap, last lap, best lap, typical lap, pace
    against his, car model; his place, fuel, laps left, stint; who's around him, the clock, the leader, the flag, cars in
    the pits. Built 12-28: **car numbers**, and his "every car keeps that information": each car's last stop and laps
    since, in races, ovals too (his), in his words: "pit 3 laps before/after you, probably took tires" (the kind a guess
    from how long it stood; before his own stop, "pit 4 laps ago"; "probably fuel only" and "probably stops again" are
    Claude's). A stop of 3 s or more is kept (Pocono's splashes stood 5 to 6 s); its lap is his as it went in. Open: no
    kind on an oval until his own stop times a fill (a splash under 10 s doesn't) and the tyre times there are known; the pit
    window's "lap it last filled up" (`PitWindow.FilledAt`) still counts only 10 s stops, so misses those splashes. To
    check: his incidents and allowance on demand.
  - **Phrases, his:** a phrase asks for its request when the whole phrase is heard, its words in order (his: "by
    default"), capitals and punctuation aside; the phrase of most words wins, and two of as many words on different
    requests are no answer, not a guess. The loose words go.
  - **Starting requests (Claude's, editable):** car ahead (name and place, gap, last lap, typical lap, last stop), gap ahead, gap behind, race update, fuel update, strategy update.
  - **Checked as he types (his: "we need to check it against the other call requests to see if there's potential
    conflict"):** refused: the same phrase on another request. Warned: a phrase inside another (which request each goes
    to); one that sounds like another, by Soma's phonemes, a setting for how close (warn by default, his: "we'll see how it
    goes"); his past questions from the log that would now go elsewhere. The starting requests pass every check (a test).
  - **Drivers too, his:** names, car numbers and car models ("the Mercedes or the AMG or the McLaren 720"): with the black
    box off, the number or the model may be all he has. Primed for Whisper and checked against the phrases when a session
    loads.
  - **The chat goes, his ("a half-baked thought ... not needed anymore"):** What Soma said is the list of what Soma said
    again; the typing box and Hold to talk go. The Ask tab shows every answer.

### DRE's voice commands as a menu

- **DRE's voice commands as a menu** (12-13, his: "make note of them for soma ... haven't dug into what i want"):
  [dre-commands.md](../dre-commands.md) lists all 521 commands from DRE, the app he used before, plus how DRE
  understands a request (one slot for any driver, split then match by meaning) and Claude's picks that feed the
  items here (Requests, Keep me posted, Pit margin, Hold and repeat, Weather). Nothing picked yet.

### "Keep me posted on X"

- **"Keep me posted on X"** by voice: a watch list, topic → how often; needs the voice router.

### Chat out of the seat

- **Chat out of the seat** (12-09): the What Soma said tab becomes a conversation, e.g. strategy
  before a race. Needs the voice router / LLM.
  - **His, 12-27:** "make that a chat log of some sort, similar to dre ... a way to directly interact with soma without
    having to speak to it". Claude's read: typed questions skip mishearing, so the answers can be built and tested
    before the voice is good; a spoken question then lands in the same chat as what Soma heard, where a mishearing shows.
  - **Built (12-27, `claude/question-clips`):** What Soma said reads top to bottom, newest at the bottom, following the newest
    line unless he scrolls up (his); a box to type in. A typed question is answered in writing, a spoken one aloud (his:
    "text for text, speech for speech"); every question is logged for the list. Next: what a spoken clip heard, in its
    line, once Whisper reads the clips.
  - **Typed updates answered (12-27, his: "wire up the normal calls to words i'd use ... gap to car ahead, race update,
    strategy update ... fuel update ... phrases instead of specific questions"):** a word in his line picks the update
    (`Requests`: fuel, then strategy/stint/stop/box/pit, then gap/ahead/front, then race/update/where/position), answered
    on the next frame with the calls he has: the gap call; who's around him and the race clock; the fuel call; the stint
    call. Anything else is noted, and the reply names the four. His words to come: the clips and the log show them.
  - **The list beside the chat (12-28, his: "a live list of calls and expected replies"):** "You can ask" on What Soma said,
    each update with its words and what Soma would answer now, worked out once a second from the frames; a name clicked asks
    it in the chat. Built from `Requests.Known`, so a new update shows up there and in the chat's "I know" on its own.
  - **Gone (12-28, his: "a half-baked thought ... not needed anymore"):** the typing box, Hold to talk, the word matcher
    and the list beside the chat; the Ask tab (Requests you build) took their place. What Soma said is the log again,
    with his questions on the key.

### Render ahead

- **Render ahead the other lines known before their moment** (12-23): what 12-23's build left. The after-pass gap waits 5 s and
  the went-off call waits for the car to be back up to speed (both could render while they wait); the pit service line
  ("Stopping for 4 tyres, 51 litres of fuel", 2 to 3 s to make) is known before pit entry; "Leave the pits" marks he changes on the
  page have no fixed clip; a gap measured again when it's said still renders then.

### Voices

- **Kokoro dials** (12-08): per-voice speed (the 1.2x "Soma ready." showed it matters), blends.
- **Australian voice** (12-08): Kokoro has only American and British English; look at other engines.
- **Voice personalities**: traits → voice, speed, and a wording set; wording is the bigger part.

### Voice notes

- **Voice notes** (12-28, his, before Motegi practice: "I can use the push to talk for Soma as a note-taking application
  too"). 30 clips that drive, nearly all notes: setup changes, how the car felt, bugs, ideas. Wanted: a live transcript (he
  expected What Soma said to show his words), a "what I said" filter there, and his notes in the debrief by lap and turn.
  Whisper small, primed, got nearly all of them afterwards; misheard: "exit of 8" as "exit of A", "9 TC" as "90C". The
  `claude/ask-pieces` branch keeps each clip in the call log as said by "you": build on that.
  - **Built (12-30, with Requests):** the live transcript: each clip's words in What Soma said as his, and a .txt beside the
    clip; a clip starting with the note word is a note. Open: the "what I said" filter, and his notes in the debrief by lap and
    turn (the .txt files are there to read).

### A pip while a call plays

- **A pip while a call plays** (12-28, his voice notes 17:48 "sometimes there's no beeps after my push to talk", 18:05 "I'm
  gonna guess it breaks when I'm trying to talk over Soma"). By design the pip is skipped while a call plays (human test
  Question clips); he didn't know, so the app should say so or pip anyway. With minimum speeds on, it happened often.

### Hold and repeat

- **Hold and repeat** (12-09): Soma steps on him in voice chat. A wheel or Stream Deck button holds
  the engineer (calls queue, stale ones dropped); another repeats the last or the held calls. Then
  automatic: wait while anyone transmits on iRacing radio (`RadioTransmitCarIdx`), or on his mic
  for Discord. "Soma, stop" by voice needs the router. Open: wheel or Stream Deck.
