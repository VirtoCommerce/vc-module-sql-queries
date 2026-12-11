using System;
using System.Data;

namespace VirtoCommerce.SqlQueries.Data.Services;

internal static class DataColumnExtensions
{
    public static bool IsNumeric(this DataColumn column)
    {
        var type = Nullable.GetUnderlyingType(column.DataType) ?? column.DataType;
        return Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;
    }
}
