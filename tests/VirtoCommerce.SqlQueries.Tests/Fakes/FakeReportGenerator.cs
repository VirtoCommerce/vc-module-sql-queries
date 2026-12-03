using System.Data;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class FakeReportGenerator : ISqlQueryReportGenerator
{
    public const string ReportFormat = "test";
    public const string ContentTypeValue = "text/plain";

    public string Format => ReportFormat;
    public string ContentType => ContentTypeValue;

    public SqlQueryReport GenerateReport(DataTable table, SqlQueryReportContext context) => new() { ContentType = ContentType, Content = [] };
}
