using System.Buffers;
using System.Data;
using System.Linq;
using System.Text;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Data.Services;

public class CsvSqlQueryReportGenerator : ISqlQueryReportGenerator
{
    // RFC 4180 fixes the CSV record separator at CRLF, independent of the host OS. StringBuilder
    // .AppendLine would otherwise emit "\n" on Linux and break consumers that split on "\r\n".
    private const string RecordSeparator = "\r\n";

    private static readonly SearchValues<char> FormulaStartCharacters =
        SearchValues.Create(['=', '+', '-', '@', '\t', '\r']);

    public string Format => "csv";
    public string ContentType => "text/csv";
    public int Priority => 10;

    public virtual SqlQueryReport GenerateReport(DataTable table, SqlQueryReportContext context)
    {
        var stringBuilder = new StringBuilder();
        WritePreamble(stringBuilder);

        var columns = table.Columns.Cast<DataColumn>().ToArray();
        var allowFormulaPrefix = columns.Select(column => !IsNumericColumn(column)).ToArray();

        var columnNames = columns.Select(column => EscapeField(column.ColumnName, allowFormulaPrefix: true));
        stringBuilder.AppendJoin(',', columnNames).Append(RecordSeparator);

        foreach (DataRow row in table.Rows)
        {
            var fields = row.ItemArray.Select((field, i) => EscapeField(field?.ToString(), allowFormulaPrefix[i]));
            stringBuilder.AppendJoin(',', fields).Append(RecordSeparator);
        }

        var report = AbstractTypeFactory<SqlQueryReport>.TryCreateInstance();
        report.Content = Encoding.UTF8.GetBytes(stringBuilder.ToString());
        report.ContentType = ContentType;

        return report;
    }

    // U+FEFF encodes to the UTF-8 BOM so Excel detects the encoding when the file is opened directly.
    // Override to a no-op when writing for a consumer that does not expect a BOM.
    protected virtual void WritePreamble(StringBuilder stringBuilder)
    {
        stringBuilder.Append('\uFEFF');
    }

    protected virtual bool IsNumericColumn(DataColumn column)
    {
        return column.IsNumeric();
    }

    protected virtual string EscapeField(string value, bool allowFormulaPrefix)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        var sanitized = allowFormulaPrefix && IsFormulaStartCharacter(value[0])
            ? "'" + value
            : value;
        return "\"" + sanitized.Replace("\"", "\"\"") + "\"";
    }

    private static bool IsFormulaStartCharacter(char character)
    {
        return FormulaStartCharacters.Contains(character);
    }
}
