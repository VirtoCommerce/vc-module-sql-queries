using System;
using System.Data;
using System.Linq;
using System.Text;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Data.Services;

public class CsvSqlQueryReportGenerator : ISqlQueryReportGenerator
{
    private static readonly char[] FormulaStartCharacters = ['=', '+', '-', '@', '\t', '\r'];

    public string Format => "csv";
    public string ContentType => "text/csv";
    public int Priority => 10;

    public virtual SqlQueryReport GenerateReport(DataTable table, SqlQueryReportContext context)
    {
        var stringBuilder = new StringBuilder();

        var columns = table.Columns.Cast<DataColumn>().ToArray();
        var allowFormulaPrefix = new bool[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            allowFormulaPrefix[i] = !IsNumericColumn(columns[i]);
        }

        var columnNames = columns.Select(column => EscapeField(column.ColumnName, allowFormulaPrefix: true));
        stringBuilder.AppendLine(string.Join(",", columnNames));

        foreach (DataRow row in table.Rows)
        {
            var fields = row.ItemArray.Select((field, i) => EscapeField(field?.ToString(), allowFormulaPrefix[i]));
            stringBuilder.AppendLine(string.Join(",", fields));
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(stringBuilder.ToString());

        var report = AbstractTypeFactory<SqlQueryReport>.TryCreateInstance();
        report.Content = [.. preamble, .. body];
        report.ContentType = ContentType;

        return report;
    }

    protected virtual bool IsNumericColumn(DataColumn column)
    {
        return Type.GetTypeCode(Nullable.GetUnderlyingType(column.DataType) ?? column.DataType) is >= TypeCode.SByte and <= TypeCode.Decimal;
    }

    private static string EscapeField(string value, bool allowFormulaPrefix)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        var sanitized = allowFormulaPrefix && FormulaStartCharacters.Contains(value[0])
            ? "'" + value
            : value;
        return "\"" + sanitized.Replace("\"", "\"\"") + "\"";
    }
}
