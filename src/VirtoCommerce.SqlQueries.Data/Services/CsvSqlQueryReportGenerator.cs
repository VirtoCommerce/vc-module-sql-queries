using System.Data;
using System.Linq;
using System.Text;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Data.Services;

public class CsvSqlQueryReportGenerator : ISqlQueryReportGenerator
{
    // Characters that CSV consumers (Excel, LibreOffice) interpret as the start of a formula when they
    // appear at the beginning of a cell. OWASP recommends prefixing any such cell with a single quote
    // so the consumer renders it as plain text instead. See CWE-1236.
    private static readonly char[] FormulaStartCharacters = ['=', '+', '-', '@', '\t', '\r'];

    public string Format => "csv";
    public string ContentType => "text/csv";
    public int Priority => 10;

    public virtual SqlQueryReport GenerateReport(DataTable table, SqlQueryReportContext context)
    {
        var stringBuilder = new StringBuilder();

        var columnNames = table.Columns.Cast<DataColumn>().Select(column => EscapeField(column.ColumnName));
        stringBuilder.AppendLine(string.Join(",", columnNames));

        foreach (DataRow row in table.Rows)
        {
            var fields = row.ItemArray.Select(field => EscapeField(field?.ToString()));
            stringBuilder.AppendLine(string.Join(",", fields));
        }

        var report = AbstractTypeFactory<SqlQueryReport>.TryCreateInstance();
        report.Content = Encoding.UTF8.GetBytes(stringBuilder.ToString());
        report.ContentType = ContentType;

        return report;
    }

    private static string EscapeField(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        var sanitized = FormulaStartCharacters.Contains(value[0]) ? "'" + value : value;
        return "\"" + sanitized.Replace("\"", "\"\"") + "\"";
    }
}
