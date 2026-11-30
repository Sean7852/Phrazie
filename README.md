# Phrazie

A high-performance, cross-platform VJ desktop application built with Avalonia UI and .NET 9. Phrazie is designed for DJs who want professional-grade live visuals without a dedicated VJ, allowing for precise, timing-based visual orchestration with minimal live interaction.

## Core Philosophy: Live Visual Timing

Phrazie moves away from traditional, manual VJing. Its core strength is **Timing-Based Automation**. You can pre-schedule visual state changes to occur exactly on musical transitions without interrupting your DJ performance.

- **Musical Timing:** Trigger visuals based on bars or phrases (e.g., "Drop in 8 bars", "Break in 4 bars").
- **State-Based Workflow:** Arrange clips into distinct states (Normal, Break, Drop) and switch between them seamlessly.
- **Set Consistency:** Map specific video collections to your sets to maintain a consistent vibe while allowing for randomized, dynamic clip selection.

## Key Features (MVP)

- **Dynamic Trigger System:** Schedule visual transitions precisely by bars or seconds.
- **Smart Collection Management:** Organize your visual assets into "Collections" and "States" (Normal/Break/Drop).
- **Randomized Playback:** Keep visuals fresh by automatically cycling through a pool of clips assigned to the current state.
- **Mobile Remote Control:** A web-based remote to trigger state changes and monitor countdowns from your phone or tablet.
- **Dual-Display Output:** High-performance video output dedicated to the club screen/projector.
- **Emergency Switch:** Instantly clear or black-out the visual output in one click.

## Solution Structure

```
Phrazie.sln
└── src/
    ├── Phrazie.Desktop/   Avalonia UI — windows, views, view models
    ├── Phrazie.Core/      Application logic, MIDI input, playback engine
    └── Phrazie.Data/      Rekordbox SQLite + binary file parsing
```

### Project responsibilities

| Project | Role | Key dependencies |
|---|---|---|
| `Phrazie.Desktop` | UI shell, navigation, video output window | Avalonia 12, Avalonia.Themes.Fluent |
| `Phrazie.Core` | Playlist sync, MIDI mapping, video scheduling | NAudio (MIDI), → Phrazie.Data |
| `Phrazie.Data` | Read Rekordbox `master.db`, parse `.pdb`/`.edb` files | Microsoft.Data.Sqlite, Dapper |

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9)
- Pioneer Rekordbox installed (for database access)

## Getting Started

```bash
git clone https://github.com/your-org/phraze.git
cd phraze
dotnet build Phrazie.sln
dotnet run --project src/Phrazie.Desktop
```

## Rekordbox Database

Rekordbox stores its library in a SQLite database (`master.db`) located at:

| OS | Path |
|---|---|
| Windows | `%APPDATA%\Pioneer\rekordbox\master.db` |
| macOS | `~/Library/Application Support/Pioneer/rekordbox/master.db` |

Phrazie opens the database **read-only** and never modifies it.

## Testing

```bash
dotnet test Phrazie.sln
```

Tests live in `tests/Phrazie.Tests` (xUnit) and run in a few seconds. GitHub Actions (`.github/workflows/ci.yml`)
builds and runs them on **Windows and macOS** for every push to `main` and every pull request.

| Area | What's covered |
|---|---|
| `Timing/` | Bars/seconds → milliseconds at any BPM, countdown labels, trigger fire / cancel / replace |
| `Playback/` | Clip selection per PlaybackMode, transition pool picking and durations |
| `Database/` | Collections, states, clips: create, update, reorder, delete cascades, reopen, schema migration. Each test uses its own temp database — never your real library |
| `Diagnostics/` | Avalonia log formatting, log pruning |

Tests marked `Skip = "Known bug: …"` describe real bugs that aren't fixed yet. Fix the bug, delete the `Skip`, and the test guards it from then on.

## Diagnostics

Phrazie records what it was doing so crashes and freezes can be debugged afterwards. Everything goes to
`<LocalAppData>/Phrazie/logs` (`%LOCALAPPDATA%\Phrazie\logs` on Windows, `~/Library/Application Support/Phrazie/logs` on macOS),
or use **Settings → Account → Open logs folder**.

| File | Written when | Kept |
|---|---|---|
| `phrazie-<time>.log` | Every run: start-up, playback (play / swap / stop, slow VLC stops), triggers, projection, VLC and Avalonia errors | last 10 runs |
| `crash-<time>.txt` | An unhandled exception is about to take the app down | last 10 |
| `hang-<time>.dmp` | The UI thread stops responding for 5 s after the main window has opened | last 3 |

To read a hang dump: `dotnet tool install -g dotnet-dump`, then `dotnet-dump analyze hang-<time>.dmp` and `clrstack -all`.
Thread 2's stack shows what froze the UI. The dump can also be opened in Visual Studio (Debug → Open dump file).

Debug builds can self-test this: set `PHRAZIE_DIAG_TEST=hang`, `crash` or `crash-bg` before launching, and the fault fires 3 s after the window opens.

Not covered: a hard native crash inside VLC itself (access violation) kills the process before .NET code can run, so it leaves only
the log up to that point and an entry in Windows Event Viewer / macOS Console.

## License

MIT
