# XAUDataExporter

## Codex workflow

- This `AGENTS.md` is the project instruction entry point for Codex, including GPT-6 Astra.
- Read the affected implementation and callers before editing; reuse existing patterns and keep changes scoped to the requested outcome.
- Complete authorized work through verification. Resolve routine reversible choices from context; ask only when missing information materially changes correctness or scope, and continue independent work while waiting.
- Preserve existing user changes and project safeguards. Treat deployment instructions as a procedure to use when deployment is requested, not as an automatic step for every edit.
- For documentation-only changes, verify paths, commands, references, and the diff; no application build is required. For code changes, use the project checks below and report any runtime surface that remains unverified. Repeat checks only after relevant changes or failures.
- Keep the handoff concise: what changed, verification results, and remaining blockers. Do not present old verification notes as fresh evidence.

A non-trading cTrader cBot that exports XAU/USD (gold) candle history to CSV files plus a
per-tick live-price file, consumed by an EXTERNAL trading dashboard. Places no orders
(`AccessRights.None`).

## Architecture
- Single file: `XAUDataExporter.cs` (namespace `cAlgo.Robots`, class `XAUDataExporter : Robot`).
- On start: resolves export dir `~/cAlgo/Data/cBots/XAUDataExporter/`, loads 6 timeframes via
  `MarketData.GetBars`, subscribes to per-timeframe `BarOpened`, does an initial export.
- Per timeframe bar close: rewrites only that timeframe's CSV (`XAU_D1.csv` … `XAU_M1.csv`),
  each holding the last N candles (N from parameters).
- On every tick (`OnTick` -> `WriteLastUpdate`): rewrites `last_update.txt` (timestamp,
  symbol, bid, ask, spread) — the dashboard's exact-current-price source.

## Output format (DO NOT CHANGE — external dashboard depends on it)
Each CSV: line 1 `# timezone: UTC+7 (Asia/Ho_Chi_Minh)`, line 2
`datetime,open,high,low,close,volume`, then rows. Prices `F2` with `.` decimals, volume is
`TickVolume`. Timestamps are bar OpenTime + 7h (fixed offset; VN has no DST).
`last_update.txt` is `key : value` lines.

## Consumer: TRADING DASHBOARD
The output is parsed by `~/Documents/Claude/Projects/TRADING DASHBOARD`:
- CSVs: `xau_analys/utils/io_utils.py::read_csv` — skips `#` lines, `csv.DictReader` on the
  header, datetime fmt `%Y-%m-%d %H:%M:%S`, OHLC via Python `float()`. `volume` is ignored.
- Live price: `io_utils.py::read_last_update` — `partition(":")` on the FIRST colon (so
  datetime's time-colons survive), `key.strip().lower()`, strips `$` from spread, `float()`.
- Filenames are an explicit list `config.py::CSV_FILES` (the 6 `XAU_*.csv` + `last_update.txt`);
  the dashboard never globs, so transient `*.tmp` files are invisible to it.
- Live loop `data_io/csv.py::safe_read_live_if_changed` gates on `last_update.txt` `mtime_ns`.

## Compatibility invariants

- Keep `CultureInfo.InvariantCulture`: Python consumers require `.` decimal separators.
- Preserve explicit LF line endings and atomic temp-file replacement so readers never observe partial content.
- Recheck the current dashboard parser and export files before changing the contract; past compatibility checks do not establish current consumer behavior.

## Parameters
Per-timeframe candle counts: D1=10, H4=21, H1=72, M30=96, M5=144, M1=240.

## Conventions
- Robot `TimeZone = UTC`; VN time applied manually via `VN_OFFSET_HOURS = 7`.
- Comments are in Vietnamese.
- All numeric/date formatting MUST use `CultureInfo.InvariantCulture` to guarantee `.`
  decimals (a comma-decimal locale would otherwise corrupt the CSV).
- **`cAlgo.API` defines its own `File` type** — always fully-qualify `System.IO.File`
  (e.g. in `WriteAtomic`), or you get `CS0104` ambiguous-reference build errors.

## Building / compile-check
- This repo ships `XAUDataExporter.csproj` (net6.0 + `cTrader.Automate`) for local
  `dotnet build` compile-checks. It sets `AlgoPublish=false` so building here does NOT publish
  an `.algo`. (Without that, the `cTrader.Automate` target names the `.algo` after the project
  dir's PARENT and copies it to `~/cAlgo/Sources/Robots/` — here that'd be a stray
  `cTrader Source Codes.algo`.) Run `dotnet build "XAUDataExporter.csproj"` for code changes; compilation does not establish cTrader runtime behavior.

## Deployment / sync (two locations — repo is source of truth)
- Repo (canonical source): this folder.
- cTrader build/deploy project: `~/cAlgo/Sources/Robots/XAUDataExporter/XAUDataExporter/`
  (`XAUDataExporter.csproj` + `XAUDataExporter.cs`); its csproj keeps `AlgoPublish` on
  (default), so `dotnet build` there republishes `~/cAlgo/Sources/Robots/XAUDataExporter.algo`,
  which is what cTrader loads.
- To deploy: copy this repo's `XAUDataExporter.cs` over the cTrader project's copy, then
  `dotnet build` that project. In cTrader, stop/restart the bot instance (no hot-reload).
- The two `.cs` files must stay identical; verify with `diff`. Do NOT copy the repo csproj into
  the cTrader project (their `AlgoPublish` settings intentionally differ).

## Known gotchas
- Files written in place historically; now use atomic temp-file + replace so external readers
  never catch a half-written file.
- Keep the version string consistent via the single `Version` constant.
