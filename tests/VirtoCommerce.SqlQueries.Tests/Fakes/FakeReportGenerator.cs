using System.Data;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class FakeReportGenerator : ISqlQueryReportGenerator
{
    public const string ReportFormat = "test";

    public string Format => ReportFormat;
    public string ContentType => "text/plain";

    public SqlQueryReport GenerateReport(DataTable table, SqlQueryReportContext context) => new() { ContentType = ContentType, Content = [] };
}
