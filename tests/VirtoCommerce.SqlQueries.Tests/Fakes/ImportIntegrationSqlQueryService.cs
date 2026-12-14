using System;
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
    public Exception ThrowOnSave { get; set; }
    public Func<IList<SqlQuery>, bool> ThrowWhen { get; set; }

    public override async Task SaveChangesAsync(IList<SqlQuery> models)
    {
        await BeforeSaveChanges(models);

        if (ThrowOnSave is not null && (ThrowWhen is null || ThrowWhen(models)))
        {
            throw ThrowOnSave;
        }

        Saved.AddRange(models);
    }
}
