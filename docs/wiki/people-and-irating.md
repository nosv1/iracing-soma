# People and iRating

## Race history (12-08)

Every race he's in is kept in `history/races.json` (repo root, gitignored): subsession, date,
track, series, his finish, and each driver's iRacing ID, name, iRating and finish. Updated as
results come in; seeded from the recordings on start. On joining an event: "You've raced 3 of these
drivers before: Smith twice, ..." (three most-raced; iRacing's name digits, "Perez6", dropped).
The full list is in the log. Identity is the iRacing customer ID, not the name.

## Strength of field and iRating line (12-08)

Said on joining, over his car class only:
- "Strength of field 1893. You're 15th of 30 by iRating": iRacing's SoF, the exponential average
  `1600/ln2 · ln(n / Σ e^(-iR·ln2/1600))`.
- "P15 or better gains iRating": ported from the broadcast project (`irating.py`), the community's
  reverse-engineered formula, an estimate. Tested: the C# matches the Python on the Spa field to 4
  decimals (+95.2098 for a win, -96.1902 for last).
