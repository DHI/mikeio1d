# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

MIKE IO 1D is a Python package for reading and manipulating MIKE 1D result files (res1d, res, resx, out, xns11 formats). It uses .NET interoperability via `pythonnet` to access DHI MIKE 1D libraries bundled in `src/mikeio1d/bin/`.

The package is fundamentally a Python wrapper around the [DHI MIKE 1D .NET library](https://docs.mikepoweredbydhi.com/engine_libraries/mike1d/mike1d_api/). The key .NET namespaces are `DHI.Mike1D.ResultDataAccess`, `DHI.Mike1D.Generic`, and `DHI.Mike1D.CrossSectionModule`. The .NET assemblies (version 25.0.3) are downloaded from NuGet at install time and placed in `src/mikeio1d/bin/`. On Linux, the MIKE Core native libraries come from `DHI.MikeCore.Linux.ubuntu22` (23.0.3, the newest Linux build on nuget.org).

**Requirements:** Python 3.13–3.15 (64-bit only), `uv` package manager, .NET 8.0 Runtime (Linux) or VC++ redistributables (Windows).

## Commands

**Always run `uv sync` first** before running tests or other commands. This triggers the hatch build hook that downloads the DHI .NET DLLs into `src/mikeio1d/bin/`.

If the binaries have been removed (e.g. via `git clean -dxf src/mikeio1d/bin`), `uv sync` alone won't re-download them — use `--reinstall` to force the hook to run again:

```bash
uv sync --reinstall --group dev --group test --group notebooks --python 3.15
```

```bash
# Install dev dependencies (use highest supported version, currently 3.15)
# Uses --group (PEP 735 dependency-groups), not --extra
uv sync --group dev --group test --group notebooks --python 3.15
```

Everything else goes through the [`just`](https://just.systems) command runner. Call the
recipes rather than the tools behind them; `just` with no arguments lists them all.

```bash
just lint            # ruff check + format check; fast, run it after every change
just lint-changed    # stricter annotation/docstring rules, only on files changed vs main
just api             # public API (__all__) vs source and docs; see below
just fix             # apply formatting and safe lint fixes

just test                                    # all tests
just test tests/test_res1d.py::test_name -v  # extra arguments go to pytest
just test -m optional_dependency             # optional dependency tests
just test-ci                                 # the CI configuration

just check           # lint + test: run before opening a PR
```

The local `.pytest.ini` excludes slow tests and experimental tests by default. CI uses `.pytest-ci.ini`.

### Public API

The public API is the names in each package's `__all__`, plus every non-underscore member of
an exported class. A module or package whose name starts with a single underscore
(`network/_graph.py`) is private, along with everything inside it; dunders like `__init__` are
not. Public packages re-export what callers need from private modules. `just api` checks that declaration against the source and the docs: every
package has an `__all__`, docs and notebooks import only exported names, every export is
mentioned in the docs, and public signatures don't expose .NET or private types. It reads files
without importing anything, so it takes well under a second.

`just api` still reports existing drift and is not yet part of `just lint` or CI. Don't add
new findings: when you add or change public API, update `__all__`, the docstring, the tests
and any docs or notebook that shows it.

## Architecture

### Entry Points

- `mikeio1d.open(filename)` — factory function returning `Res1D` or `Xns11`
- `mikeio1d.Res1D` — reads network/catchment result files (`.res1d`, `.res`, `.resx`, `.out`, `.prf`, etc.)
- `mikeio1d.Xns11` — reads/writes cross-section geometry files (`.xns11`)

### Core Submodule Map

| Submodule | Purpose |
|---|---|
| `result_network/` | Network structure: `ResultNetwork`, `ResultNode`, `ResultReach`, `ResultCatchment`, `ResultStructure` |
| `result_reader_writer/` | File I/O, merging result files |
| `result_query/` | Query builder for extracting time series |
| `filter/` | Time, name, and quantity filtering |
| `quantities/` | `TimeSeriesId` — identifies a time series; derived quantities |
| `cross_sections/` | `CrossSection`, `CrossSectionCollection` geometry |
| `geometry/` | Geographic coordinate/projection support (optional geopandas) |
| `pandas_extension/` | Custom pandas accessor (`.mikeio1d` namespace on DataFrames) |
| `experimental/` | Optional NetworkX graph and xarray integrations |
| `mikenet/` | .NET library loader |
| `dotnet.py` | .NET interop utilities |
| `bin/` | Bundled DHI .NET DLLs (downloaded from NuGet at install time) |
| `util/DHI.Mike1D.MikeIO/` | C# utility project — compiled at install, output goes to `bin/DHI.Mike1D.MikeIO/` |

### Data Flow

`Res1D` uses `pythonnet` to load the .NET libraries in `bin/`, then exposes result data through a lazy-loading `ResultNetwork` tree. Calling `.read()` or accessing a quantity via the network tree returns a pandas DataFrame. Filtering is applied via the `filter/` module before reading.

### C# Utility Library (`util/DHI.Mike1D.MikeIO/`)

A small C# project that is compiled during `uv sync` (via `scripts/util_builder.py`) and placed at `src/mikeio1d/bin/DHI.Mike1D.MikeIO/DHI.Mike1D.MikeIO.dll`. It provides utilities that are awkward to implement purely in Python against the .NET API:

| Class | Purpose |
|---|---|
| `ResultMerger` | Merges multiple `.res1d` files end-to-end |
| `LTSResultMerger*` | Specialized mergers for LTS (Long-Term Statistics) result types |
| `ResultDataCopier` | Copies result data between `ResultData` objects |
| `ResultDataExtensions` | Extension methods on `ResultData` |
| `DataEntry` | Helpers for reading individual data entries |

**To rebuild manually** (e.g. after changing the C# source or upgrading .NET SDK):

```bash
# NuGet assemblies must already be in src/mikeio1d/bin/ first
dotnet build --configuration Release util/DHI.Mike1D.MikeIO/DHI.Mike1D.MikeIO.csproj
# Then copy the output (or just re-run the full install):
python scripts/install_dependencies.py
```

### Test Data

Tests use fixtures from `tests/testdata/` (accessed via a generated `testdata` module with path constants). Expected DataFrames are stored as `.parquet` files in `tests/testdata/expected_results/` for regression testing with `assert_frame_equal`.

## Code Style

- Line length: 100 characters
- Ruff with numpy-style docstrings (PD, NPY, FA, D rules)
- Formatter: `ruff format`

### Imports

Import order is maintained by hand — ruff's `I` (isort) rule is in `lint.ignore`,
because the order within a group is semantic rather than alphabetical. When adding
an import, follow the file you are editing.

- One name per line is preferred, so diffs stay readable, but a short combined
  import is fine.
- `from __future__ import annotations` first, then a `TYPE_CHECKING` block if the
  module needs one, then stdlib, third-party, and the package's own modules.
- `DHI.*` and `System` come last, in a group of their own separated by a blank line.
  They are .NET assemblies loaded through pythonnet, and keeping them apart makes a
  module's interop surface obvious. They do not take the parenthesised form, so one
  statement per name.
- Within a group, put related modules together and the more central ones first.

`src/mikeio1d/result_network/result_reach.py` is the worked example.

## Troubleshooting

**CLR / `BadImageFormatException` when loading DLLs**

Some files in `src/mikeio1d/bin/` (e.g. `DHI.Chart.Map.dll`) are native (non-.NET) DLLs. `mikenet.load_all()` skips them with a warning; individual `load_*` calls on a native DLL will also warn and skip. If a _managed_ assembly fails to load, the most common cause is stale or mismatched DLLs — force a clean reinstall:

```bash
uv sync --reinstall --group dev --group test --python 3.15
```

**`DHI.Mike1D.MikeIO` import error**

The internal C# utility DLL at `src/mikeio1d/bin/DHI.Mike1D.MikeIO/` is built from source at install time. If it's missing or was compiled against a different assembly version, rebuild it:

```bash
dotnet build --configuration Release util/DHI.Mike1D.MikeIO/DHI.Mike1D.MikeIO.csproj
python scripts/install_dependencies.py  # copies DLL to correct location
```

**pythonnet / Python version issues**

Use Python 3.13–3.15 (64-bit). Check `pythonnet>=3.0.0` is installed.
