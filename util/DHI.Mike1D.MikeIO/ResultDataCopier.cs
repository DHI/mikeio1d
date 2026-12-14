using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DHI.Mike1D.ResultDataAccess;

namespace DHI.Mike1D.MikeIO
{
  /// <summary>
  /// Class which copies in the result data time series into
  /// an allocated memory specified by a pointer.
  /// </summary>
  public class ResultDataCopier
  {
    /// <summary>
    /// Instance of ResultData object to work with.
    /// </summary>
    public ResultData ResultData { get => _resultData; set => _resultData = value; }
    private ResultData _resultData;

    /// <inheritdoc cref="ResultDataCopier" />
    public ResultDataCopier(ResultData resultData)
    {
      _resultData = resultData;
    }

    /// <summary>
    /// Creates and empty list for DataEntry objects.
    /// </summary>
    public List<DataEntry> GetEmptyDataEntriesList()
    {
      return new List<DataEntry>();
    }

    /// <summary>
    /// Copies all the ResultData data items into memory specified by a given pointer.
    /// </summary>
    public void CopyData(IntPtr intPointer)
    {
      var dataEntries = GetAllDataEntries();
      CopyData(intPointer, dataEntries);
    }

    /// <inheritdoc cref="MikeIO.ResultDataExtensions.GetAllDataEntries"/>
    public List<DataEntry> GetAllDataEntries()
    {
      return _resultData.GetAllDataEntries();
    }

    /// <summary>
    /// Copies the given data entries into memory specified by a pointer, expecting
    /// each data entry to have as many values as the result data has time steps.
    /// </summary>
    public void CopyData(IntPtr intPointer, List<DataEntry> dataEntries)
    {
      CopyData(intPointer, dataEntries, _resultData.NumberOfTimeSteps);
    }

    /// <summary>
    /// Copies the given data entries into memory specified by a pointer.
    /// <para>
    /// The memory must hold <paramref name="numberOfTimeSteps"/> float values for
    /// each data entry, one data entry after the other. A data entry whose time
    /// series has a different length throws before any of it is written, so the
    /// copy never writes past the end of the memory.
    /// </para>
    /// </summary>
    public void CopyData(IntPtr intPointer, List<DataEntry> dataEntries, int numberOfTimeSteps)
    {
      foreach (var dataEntry in dataEntries)
      {
        var dataItem = dataEntry.DataItem;
        var elementIndex = dataEntry.ElementIndex;

        float[] data = dataItem.CreateTimeSeriesData(elementIndex);
        if (data.Length != numberOfTimeSteps)
          ThrowTimeSeriesLengthMismatch(dataEntry, data.Length, numberOfTimeSteps);

        Marshal.Copy(data, 0, intPointer, numberOfTimeSteps);

        int size = sizeof(float);
        intPointer = IntPtr.Add(intPointer, numberOfTimeSteps * size);
      }
    }

    /// <summary>
    /// Throws for a data entry whose time series has <paramref name="length"/> values
    /// instead of the expected <paramref name="numberOfTimeSteps"/>.
    /// </summary>
    private static void ThrowTimeSeriesLengthMismatch(DataEntry dataEntry, int length, int numberOfTimeSteps)
    {
      var dataItem = dataEntry.DataItem;
      string message =
        $"Time series of '{dataItem.Quantity.Id}' in {dataItem.ItemTypeGroup} {dataItem.NumberWithinGroup}, " +
        $"element {dataEntry.ElementIndex}, has {length} values, " +
        $"but {numberOfTimeSteps} time steps were expected.";

      throw new ArgumentException(message, nameof(numberOfTimeSteps));
    }
  }
}
