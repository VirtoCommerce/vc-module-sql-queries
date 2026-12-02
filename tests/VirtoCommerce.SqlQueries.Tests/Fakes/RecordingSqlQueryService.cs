using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class RecordingSqlQueryService : ISqlQueryService
{
    public List<SqlQuery> Saved { get; } = [];

    public Task SaveChangesAsync(IList<SqlQuery> models)
    {
        Saved.AddRange(models);
        return Task.CompletedTask;
    }

    public Task<IList<SqlQuery>> GetAsync(IList<string> ids, string responseGroup = null, bool clone = true) => throw new NotSupportedException();
    public Task DeleteAsync(IList<string> ids, bool softDelete = false) => throw new NotSupportedException();

    public Task<SqlQueryReport> GenerateReport(SqlQuery query, IList<SqlQueryParameter> parameters, string format, SqlQueryReportContext context) => throw new NotSupportedException();
    public Task<SqlQueryExecuteResult> ExecuteQuery(SqlQueryPreviewRequest request) => throw new NotSupportedException();
    public IList<string> GetFormats() => throw new NotSupportedException();
    public DatabaseInformation GetDatabaseInformation() => throw new NotSupportedException();
}
