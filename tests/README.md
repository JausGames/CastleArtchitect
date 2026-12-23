# Test Infrastructure

**Engine**: Unity 6000.3.10f1 (6.3 LTS), URP
**Test Framework**: Unity Test Framework 1.6.0 (built into the editor, NUnit)
**CI**: `.github/workflows/tests.yml`
**Setup date**: 2026-12-23

## Directory Layout

Unity compiles only `Assets/` and `Packages/`, so the tests live there, not here:

```
Assets/Tests/EditMode/[System]/Editor/   # Edit Mode tests: Building, Pathfinding, Siege
tests/smoke/critical-paths.md            # the /smoke-check list
production/qa/evidence/                  # screenshots and manual sign-off records
```

The project has no assembly definitions. Each test file sits in an `Editor/` folder, so it compiles
into `Assembly-CSharp-Editor`, which references NUnit and sees the game code in `Assembly-CSharp`.
Keep new tests in such a folder. A test `.asmdef` could not see the game code without first giving
`Assets/Scripts/` an `.asmdef` of its own.

There are no Play Mode tests yet, and CI runs Edit Mode only.

## Running Tests

Launch the editor through `tools/run-hidden.ps1` (see `CLAUDE.md`, "Never interrupt the user's screen"),
and close any editor that has this project open first:

```powershell
Remove-Item test-results/editmode.xml -ErrorAction SilentlyContinue
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 "C:\Program Files\Unity 6000.3.10f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults test-results/editmode.xml -logFile Logs/editmode.log
```

Exit **0** when every test passes, **2** when one fails. **1** is a compile error and writes no
results file; **3** is a failed run. Read the `<test-run>` element of the results file:
`testcasecount="0"` means nothing was compiled or found. That is not a pass. Do not add `-quit`:
`-runTests` exits by itself.

## Building the Windows Player

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/ci/build-windows.ps1
```

It writes `Builds/Windows/CastleArchitect.exe` (gitignored) and logs to `Logs/build-windows.log`.
Options are in the script's header: `-Output`, `-Development`, `-UnityPath`, `-TimeoutSeconds`.
It calls `CastleArchitect.EditorTools.BuildScript.BuildWindows` in `Assets/Editor/BuildScript.cs`,
which builds every scene enabled in Build Settings.

## Test Naming

Class `[System]Tests` in `[System]Tests.cs`, method `[Scenario]_[Expected]`.
Example: `HouseRoofTests.cs` → `Chimneys_ReachBelowTheSurface()`.

## Determinism ("same seed, same result")

CI runs the suite on Linux (`unityci/editor:ubuntu-6000.3.10f1`); local runs are on Windows. A seeded test must give
the same result on both, in any order, at any time of day:

- **Own the random state.** Give each run its own seeded generator, passed in (`new System.Random(seed)` or the
  game's own PRNG). Never `UnityEngine.Random`: its state is global, so one test's draws change the next test's.
- **No clock.** No `DateTime.Now`, `Time.time` or `Stopwatch` in a result. Pass a time in, as `CastleSaveFile.WriteCastleJson`
  takes `savedUtc`.
- **Compare what is exact.** Golden logs (waves 1–30 for a fixed seed) hold integers, ids and counts, or floats rounded
  to a fixed precision, written with `CultureInfo.InvariantCulture`. Last-bit float differences between Windows and Linux
  are possible in `Math` functions.
- **No order.** Each test builds its own state in `[SetUp]` and leaves no statics behind. Iterate sorted collections,
  never a `HashSet` or `Dictionary` order, when the order reaches a result.
- **Same seed twice.** A determinism test runs the same seed twice in one test and compares, besides any golden values.

## CI

`.github/workflows/tests.yml` runs the Edit Mode tests with `game-ci/unity-test-runner@v4` on every
push to `main` and on every pull request. A failing test fails the job. To block merging, protect
`main` and require the **Run Unity Edit Mode Tests** check.

### CI: Unity license secrets

The workflow cannot start Unity without a license. The repository owner adds these under
**Settings → Secrets and variables → Actions → New repository secret**. Nobody else should
handle the license file or the account password.

| Secret | Personal (free) license | Plus / Pro license |
|---|---|---|
| `UNITY_LICENSE` | Full contents of the `.ulf` file | not needed |
| `UNITY_SERIAL` | not needed | The serial key |
| `UNITY_EMAIL` | Unity account email | Unity account email |
| `UNITY_PASSWORD` | Unity account password | Unity account password |

For a Personal license, create the `.ulf` in Unity Hub: **Preferences → Licenses → Add → Get a free
personal license**. On Windows it is written to `C:\ProgramData\Unity\Unity_lic.ulf`. Paste the whole
file into `UNITY_LICENSE`. game-ci's guide covers the other cases, license servers included:
https://game.ci/docs/github/activation

Until the secrets exist, every run fails at the "Run Edit Mode Tests" step.

## Story Type → Test Evidence

| Story Type | Required Evidence | Location |
|---|---|---|
| Logic | Automated unit test — must pass | `Assets/Tests/EditMode/[System]/Editor/` |
| Integration | Integration test OR playtest doc | `Assets/Tests/` or `production/qa/` |
| Visual/Feel | Screenshot + lead sign-off | `production/qa/evidence/` |
| UI | Retained screenshot of each screen touched | `production/qa/evidence/` |
| Config/Data | Smoke check pass | `production/qa/smoke-*.md` |
