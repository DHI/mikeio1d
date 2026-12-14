# ADR-010: C# Utility Library for Bulk Data Access

**Status:** Accepted
**Date:** 2023

## Context

mikeio1d reaches MIKE 1D through pythonnet (see [ADR-001](001-pythonnet-interop.md)), and every call across that boundary has a fixed cost. Reading results used to cross it once per time series: `read_all()` called `CreateTimeSeriesData` for each element of each data item, put the returned .NET array into its own single-column DataFrame, and joined them all with `pd.concat`. Result files often hold thousands of time series, so reading a whole large file was dominated by interop calls and DataFrame assembly, not by the data itself.

The loop that walks data sets, data items and elements is cheap in .NET. It is only slow when Python drives it.

## Decision

Add a small C# project, `util/DHI.Mike1D.MikeIO/`, built with the package (see [ADR-008](008-nuget-build-system.md)) and loaded on import together with the MIKE 1D assemblies. Work that loops over the result data runs there, so Python makes one call per operation instead of one per time series. It was introduced in [PR #52](https://github.com/DHI/mikeio1d/pull/52).

The first use is reading into pandas. `ResultReaderCopier` allocates one NumPy array of shape (time steps, time series) and passes its address to `ResultDataCopier.CopyData`, which copies each requested time series straight into it with `Marshal.Copy`. The array is Fortran-ordered, so each time series is one contiguous block, and the DataFrame is built from it in one step (see [ADR-002](002-pandas-data-backend.md)). `DataEntry` names one element of one data item: it is how Python says which time series to copy.

The array is `float32`, because MIKE 1D stores its time data as 32-bit floats.

`ResultReaderCopier` became the default reader. The per-time-series path was kept as `ResultReaderQuery`, selectable through a `result_reader_type` argument to `Res1D`, because it was not yet clear that the copier read every kind of result file correctly. The argument was removed in 2024. In 2026 `ResultReaderQuery` was removed too, along with `ResultReaderCreator` and `ResultReaderType`, which chose between the two readers; `Res1D` now constructs `ResultReaderCopier` directly.

## Alternatives Considered

- **Keep the loop in Python**: no second language and no build step, but the cost grows with the number of time series rather than the amount of data, which is what made large files slow.
- **Batch the copy from Python** (pin each .NET array and `memmove` it into a preallocated NumPy array, as `dotnet.to_numpy` does): removes the per-column DataFrames and the concat, but still makes several interop calls per time series from a Python loop.
- **Add the helper to the MIKE 1D libraries**: no separate project to build, but a mikeio1d-specific API, copying into memory owned by NumPy, would sit in the engine libraries, and every change would wait for a MIKE 1D release.
- **Keep `float64` DataFrames**: twice the memory, with no precision gained over the stored 32-bit values.

## Consequences

- Reading whole large files became about ten times faster (as reported in PR #52), and the DataFrames take half the memory they did as `float64`.
- `CopyData` writes through a raw pointer and cannot see the array behind it. The caller tells it how many time steps the array holds, and it throws before writing a time series that has a different number of values. The rest is up to the caller: the array must be Fortran-ordered `float32` with room for exactly (number of time steps × number of data entries) values, or the copy corrupts memory instead of raising. Only `ResultReaderCopier.create_data_frame` allocates it, and new callers should go through it.
- The repository has C# code: changing it needs C#, and installing from source needs a .NET SDK (8.0 today). Wheels ship the compiled DLL, so users installing from PyPI need only the runtime.
- The library compiles against the MIKE 1D assemblies in `src/mikeio1d/bin/`, so it must be rebuilt when they are upgraded. A failed build only prints an error during install, and shows up later as an import error of `DHI.Mike1D.MikeIO`.
- The layer became the place for other work that would be slow through pythonnet: `ResultMerger` and the LTS mergers behind `Res1D.merge` ([PR #75](https://github.com/DHI/mikeio1d/pull/75), 2024).
- Its classes are .NET types, so they stay off public signatures (see [ADR-009](009-public-api-boundary.md)). `ResultQuantity.get_data_entry_net`, which returns a `DataEntry`, is the deliberate exception.
