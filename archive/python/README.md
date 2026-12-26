# The old Python version

Soma before the switch to C# (12-08). Kept to read, not run or built on; the current one is in `src/Soma.App` and `src/Soma.Core`.

- `main.py`, `src/soma`: the app. `bench`: the trials of voices and local models. `tools`, `checks-baseline.json`: its lint check.
- **The tests are silenced** (Chris, 12-25): `conftest.py` and `pyproject.toml` here skip the `tests` folder. They read the recordings in the
  repo's `tests/recordings`, so they'd need that path fixed as well.
- To run any of it, `uv sync` in this folder first. The `.venv` at the top of the repo stays: other tools use it.
