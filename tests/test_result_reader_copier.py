"""Tests for ResultReaderCopier, which reads through the C# ResultDataCopier."""

import pytest

from DHI.Mike1D.MikeIO import DataEntry
from System import ArgumentException


def test_read_raises_when_a_time_series_is_longer_than_the_time_steps(res1d_network):
    res1d_network.read()  # loads the dynamic data, so the change below is not reloaded away
    quantity = res1d_network.nodes["1"].WaterLevel
    DataEntry(quantity.data_item, quantity.element_index).ExpandTimeData(1)

    # Without the check, CopyData would write one value past the end of the NumPy array.
    with pytest.raises(ArgumentException, match="WaterLevel"):
        res1d_network.read()
