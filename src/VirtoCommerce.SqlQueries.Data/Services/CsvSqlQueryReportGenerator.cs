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

    // RFC 4180 fixes the CSV record separator at CRLF, independent of the host OS. StringBuilder
    // .AppendLine would otherwise emit "\n" on Linux and break consumers that split on "\r\n".
    private const string RecordSeparator = "\r\n";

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
        stringBuilder.Append(string.Join(",", columnNames)).Append(RecordSeparator);

        foreach (DataRow row in table.Rows)
        {
            var fields = row.ItemArray.Select((field, i) => EscapeField(field?.ToString(), allowFormulaPrefix[i]));
            stringBuilder.Append(string.Join(",", fields)).Append(RecordSeparator);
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
        return column.IsNumeric();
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
