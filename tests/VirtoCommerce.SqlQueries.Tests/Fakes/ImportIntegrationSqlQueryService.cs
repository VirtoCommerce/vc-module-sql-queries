using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Data.Services;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class ImportIntegrationSqlQueryService(IConfiguration configuration)
    : SqlQueryService(repositoryFactory: null, platformMemoryCache: null, eventPublisher: null, [new FakeReportGenerator()], configuration, settingsManager: null)
{
    public List<SqlQuery> Saved { get; } = [];

    public override async Task SaveChangesAsync(IList<SqlQuery> models)
    {
        await BeforeSaveChanges(models);
        Saved.AddRange(models);
    }
}
