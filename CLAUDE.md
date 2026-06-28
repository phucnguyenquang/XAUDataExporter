# XAUDataExporter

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

## Format verification (done — last verified 2026-06-28)
Traced every field through the dashboard parsers against the real on-disk files; all match:
- Datetime, OHLC, bid/ask/spread (`$` prefix), and key-whitespace all parse correctly.
- **InvariantCulture is REQUIRED, not just nice-to-have:** the dashboard parses numbers with
  Python `float()`, which only accepts `.` decimals. A comma-locale machine would break it.
- **Line endings are LF.** On-disk files are already LF-only (`StreamWriter.WriteLine` emitted
  `\n` on this runtime); current code writes explicit `\n` → byte-identical. The parser's
  `splitlines()`/`csv` handle either anyway.
- Atomic temp-file + `File.Replace` gives the live loop one clean `mtime` bump per tick instead
  of a partial-write window — strictly better for the dashboard.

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
  `cTrader Source Codes.algo`.) Last verified clean on .NET SDK 10.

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
