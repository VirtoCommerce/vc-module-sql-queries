using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.SqlQueries.Data.Services;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class TestSqlQueryService(DbConnection connection, IConfiguration configuration, ISettingsManager settingsManager)
    : SqlQueryService(repositoryFactory: null, platformMemoryCache: null, eventPublisher: null, [new FakeReportGenerator()], configuration, settingsManager)
{
    public void ValidateConnectionStringNameForTest(string connectionStringName)
    {
        ValidateConnectionStringName(connectionStringName);
    }

    public void ValidateConnectionStringPrefixForTest(string connectionStringName)
    {
        ValidateConnectionStringPrefix(connectionStringName);
    }

    protected override DbContext GetDbContext(string connectionStringName)
    {
        var options = new DbContextOptionsBuilder<DbContext>().UseSqlServer(connection).Options;
        return new DbContext(options);
    }
}
