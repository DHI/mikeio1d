import importlib
import subprocess
import sys
import warnings

import pytest


def test_python_patch_version_is_supported(monkeypatch):
    import mikeio1d

    original_version_info = sys.version_info
    try:
        monkeypatch.setattr(sys, "version_info", (3, 15, 2))
        with warnings.catch_warnings(record=True) as caught:
            warnings.simplefilter("always")
            importlib.reload(mikeio1d)
        assert not any("officially supports Python" in str(w.message) for w in caught)
    finally:
        monkeypatch.setattr(sys, "version_info", original_version_info)
        importlib.reload(mikeio1d)


def test_imports_without_warning():
    with warnings.catch_warnings():
        warnings.simplefilter("error")
        import mikeio1d


def test_can_import_queries_from_res1d():
    from mikeio1d.res1d import QueryDataCatchment
    from mikeio1d.res1d import QueryDataNode
    from mikeio1d.res1d import QueryDataReach
    from mikeio1d.res1d import QueryDataStructure
    from mikeio1d.res1d import QueryDataGlobal


def test_can_import_mike1d_quantities_from_res1d():
    from mikeio1d.res1d import mike1d_quantities


def test_reads_results_without_mikecore():
    # mikeio1d used to rely on importing mikecore to load the MIKE Core native libraries on
    # Linux, which broke when mikecore 1.0.0 renamed them. Block mikecore in a fresh process
    # so a dependency on it fails here even when it is installed.
    from .testdata import testdata

    script = (
        "import sys\n"
        "sys.modules['mikecore'] = None\n"
        "import mikeio1d\n"
        f"df = mikeio1d.open({testdata.network_res1d!r}).read()\n"
        "assert not df.empty\n"
    )
    result = subprocess.run([sys.executable, "-c", script], capture_output=True, text=True)
    assert result.returncode == 0, result.stderr


@pytest.mark.skipif(sys.platform != "linux", reason="Linux native libraries")
def test_native_libraries_do_not_need_libnsl():
    # Xerces is linked against libnsl.so.2 without using it, and recent Ubuntu doesn't install
    # it. The install removes the dependency (NuGetRetriever.remove_unused_needed).
    import shutil
    from pathlib import Path

    from mikeio1d.mikepath import MikePath

    readelf = shutil.which("readelf")
    if readelf is None:
        pytest.skip("readelf not available")
    libraries = sorted(Path(MikePath.mikeio1d_bin_path).glob("*.so*"))
    assert libraries
    for library in libraries:
        dynamic = subprocess.run(
            [readelf, "-d", str(library)], check=True, capture_output=True, text=True
        ).stdout
        assert "libnsl.so" not in dynamic, library.name
