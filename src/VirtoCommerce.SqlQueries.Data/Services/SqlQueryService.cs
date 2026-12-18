using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VirtoCommerce.Platform.Core.Caching;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.Platform.Data.GenericCrud;
using VirtoCommerce.SqlQueries.Core;
using VirtoCommerce.SqlQueries.Core.Events;
using VirtoCommerce.SqlQueries.Core.Exceptions;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;
using VirtoCommerce.SqlQueries.Data.Models;
using VirtoCommerce.SqlQueries.Data.Repositories;

namespace VirtoCommerce.SqlQueries.Data.Services;

public class SqlQueryService(
    Func<ISqlQueriesRepository> repositoryFactory,
    IPlatformMemoryCache platformMemoryCache,
    IEventPublisher eventPublisher,
    IEnumerable<ISqlQueryReportGenerator> generators,
    IConfiguration configuration,
    ISettingsManager settingsManager,
    ILogger<SqlQueryService> logger)
    : CrudService<SqlQuery, SqlQueryEntity, SqlQueryChangingEvent, SqlQueryChangedEvent>(repositoryFactory, platformMemoryCache, eventPublisher), ISqlQueryService
{
    private const string SqlQueryConnectionStringPrefix = "SqlQueries.";
    private const string GenericExecutionFailureMessage = "SQL query execution failed. See the platform log for details.";

    // Kept for backward compatibility of external subclasses created before the settings manager dependency was added.
    public SqlQueryService(
        Func<ISqlQueriesRepository> repositoryFactory,
        IPlatformMemoryCache platformMemoryCache,
        IEventPublisher eventPublisher,
        IEnumerable<ISqlQueryReportGenerator> generators,
        IConfiguration configuration)
        : this(repositoryFactory, platformMemoryCache, eventPublisher, generators, configuration, settingsManager: null, logger: NullLogger<SqlQueryService>.Instance)
    {
    }

    // Kept for backward compatibility of external subclasses created before the logger dependency was added.
    public SqlQueryService(
        Func<ISqlQueriesRepository> repositoryFactory,
        IPlatformMemoryCache platformMemoryCache,
        IEventPublisher eventPublisher,
        IEnumerable<ISqlQueryReportGenerator> generators,
        IConfiguration configuration,
        ISettingsManager settingsManager)
        : this(repositoryFactory, platformMemoryCache, eventPublisher, generators, configuration, settingsManager, logger: NullLogger<SqlQueryService>.Instance)
    {
    }

    protected override Task<IList<SqlQueryEntity>> LoadEntities(IRepository repository, IList<string> ids, string responseGroup)
    {
        return ((ISqlQueriesRepository)repository).GetSqlQueriesByIdsAsync(ids);
    }

    protected override Task BeforeSaveChanges(IList<SqlQuery> models)
    {
        ArgumentNullException.ThrowIfNull(models);

        foreach (var model in models)
        {
            if (model is null)
            {
                continue;
            }

            ValidateConnectionStringPrefix(model.ConnectionStringName);
        }

        return base.BeforeSaveChanges(models);
    }

    protected virtual void ValidateConnectionStringName(string connectionStringName)
    {
        ValidateConnectionStringPrefix(connectionStringName);
        ValidateConnectionStringExists(connectionStringName);
    }

    protected virtual void ValidateConnectionStringPrefix(string connectionStringName)
    {
        if (string.IsNullOrWhiteSpace(connectionStringName))
        {
            throw new ConnectionStringValidationException("Connection string name is required.");
        }

        if (!connectionStringName.StartsWith(SqlQueryConnectionStringPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConnectionStringValidationException($"Connection string '{connectionStringName}' is not available. Only names starting with '{SqlQueryConnectionStringPrefix}' are allowed.");
        }

        var suffix = connectionStringName[SqlQueryConnectionStringPrefix.Length..];
        if (string.IsNullOrWhiteSpace(suffix))
        {
            throw new ConnectionStringValidationException($"Connection string '{connectionStringName}' must have a name after the '{SqlQueryConnectionStringPrefix}' prefix.");
        }
    }

    protected virtual void ValidateConnectionStringExists(string connectionStringName)
    {
        var available = GetDatabaseInformation().ConnectionStringNames;
        if (!available.Contains(connectionStringName, StringComparer.OrdinalIgnoreCase))
        {
            throw new ConnectionStringValidationException($"Connection string '{connectionStringName}' is not available.");
        }
    }

    public virtual async Task<SqlQueryReport> GenerateReport(SqlQuery query, IList<SqlQueryParameter> parameters, string format, SqlQueryReportContext context)
    {
        ArgumentNullException.ThrowIfNull(query);

        ValidateConnectionStringName(query.ConnectionStringName);

        var generator = generators.FirstOrDefault(x => x.Format.Equals(format, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotSupportedException($"Report format '{format}' is not supported.");

        if (!query.Parameters.IsNullOrEmpty())
        {
            FillParameters(query, parameters);
        }

        var commandTimeout = await GetCommandTimeoutAsync();

        var dataTable = new DataTable();

        using var dbContext = GetDbContext(query.ConnectionStringName);
        using var connection = dbContext.Database.GetDbConnection();

        DbTransaction transaction = null;
        try
        {
            await connection.OpenAsync();
            transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            using var command = connection.CreateCommand();
            command.CommandText = query.Query;
            command.CommandTimeout = commandTimeout;
            command.Transaction = transaction;

            if (!query.Parameters.IsNullOrEmpty())
            {
                foreach (var parameter in query.Parameters)
                {
                    AddDatabaseParameter(parameter, command);
                }
            }

            using var reader = await command.ExecuteReaderAsync();
            dataTable.Load(reader);
        }
        catch (DbException exception)
        {
            throw WrapDatabaseException(exception, query.ConnectionStringName);
        }
        finally
        {
            if (transaction is not null)
            {
                await TryRollbackAsync(transaction);
                await transaction.DisposeAsync();
            }
        }

        return generator.GenerateReport(dataTable, context);
    }

    public virtual async Task<SqlQueryExecuteResult> ExecuteQuery(SqlQueryPreviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Query);

        ValidateConnectionStringName(request.ConnectionStringName);

        const int maxRowCeiling = 1000;
        var maxRows = Math.Clamp(request.MaxRows, 1, maxRowCeiling);

        var commandTimeout = await GetCommandTimeoutAsync();

        var result = new SqlQueryExecuteResult();
        var stopwatch = Stopwatch.StartNew();

        using var dbContext = GetDbContext(request.ConnectionStringName);
        using var connection = dbContext.Database.GetDbConnection();

        DbTransaction transaction = null;
        try
        {
            await connection.OpenAsync();
            transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            using var command = connection.CreateCommand();
            command.CommandText = request.Query;
            command.CommandTimeout = commandTimeout;
            command.Transaction = transaction;

            if (!request.Parameters.IsNullOrEmpty())
            {
                foreach (var parameter in request.Parameters)
                {
                    AddDatabaseParameter(parameter, command);
                }
            }

            using var reader = await command.ExecuteReaderAsync();

            var fieldCount = reader.FieldCount;
            for (var i = 0; i < fieldCount; i++)
            {
                result.Columns.Add(new SqlQueryExecuteColumn
                {
                    Name = reader.GetName(i),
                    Type = reader.GetFieldType(i)?.Name ?? "String",
                });
            }

            var rows = new List<object[]>();
            var rowCount = 0;

            while (await reader.ReadAsync())
            {
                rowCount++;

                if (rowCount <= maxRows)
                {
                    var values = new object[fieldCount];
                    reader.GetValues(values);

                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] is DBNull)
                        {
                            values[i] = null;
                        }
                    }

                    rows.Add(values);
                }

                if (rowCount > maxRows)
                {
                    break;
                }
            }

            result.Rows = rows;
            result.TotalRowCount = rowCount;
            result.IsTruncated = rowCount > maxRows;
        }
        catch (DbException exception)
        {
            throw WrapDatabaseException(exception, request.ConnectionStringName);
        }
        finally
        {
            if (transaction is not null)
            {
                await TryRollbackAsync(transaction);
                await transaction.DisposeAsync();
            }
        }

        stopwatch.Stop();
        result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;

        return result;
    }

    public virtual IList<string> GetFormats()
    {
        return generators
            .OrderByDescending(x => x.Priority)
            .ThenBy(x => x.Format, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Format)
            .ToList();
    }

    public virtual DatabaseInformation GetDatabaseInformation()
    {
        var result = AbstractTypeFactory<DatabaseInformation>.TryCreateInstance();

        result.DatabaseProvider = GetDatabaseProvider();
        var connectionStrings = configuration.GetSection("ConnectionStrings").Get<Dictionary<string, string>>();

        result.ConnectionStringNames = connectionStrings
            .Where(x => x.Key.StartsWith(SqlQueryConnectionStringPrefix, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Key)
            .ToList();

        return result;
    }

    protected virtual DbContext GetDbContext(string connectionStringName)
    {
        var optionsBuilder = new DbContextOptionsBuilder<DbContext>();

        var databaseProvider = GetDatabaseProvider();
        var connectionString = configuration.GetConnectionString(connectionStringName);

        switch (databaseProvider)
        {
            case "MySql":
                optionsBuilder.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));
                break;
            case "PostgreSql":
                optionsBuilder.UseNpgsql(connectionString);
                break;
            default:
                optionsBuilder.UseSqlServer(connectionString);
                break;
        }

        return new DbContext(optionsBuilder.Options);
    }

    protected virtual void AddDatabaseParameter(SqlQueryParameter parameter, DbCommand dbCommand)
    {
        var dbParameter = dbCommand.CreateParameter();
        dbParameter.ParameterName = parameter.Name;
        dbParameter.Value = GetParameterValue(parameter) ?? DBNull.Value;
        dbCommand.Parameters.Add(dbParameter);
    }

    protected virtual object GetParameterValue(SqlQueryParameter parameter)
    {
        var isEmpty = parameter.Value is null ||
            (parameter.Value is string stringValue && string.IsNullOrWhiteSpace(stringValue));

        return parameter.Type switch
        {
            "Integer" => isEmpty ? 0 : Convert.ToInt32(parameter.Value),
            "Decimal" => isEmpty ? 0m : Convert.ToDecimal(parameter.Value),
            "DateTime" => isEmpty ? DateTime.Today : Convert.ToDateTime(parameter.Value),
            "Boolean" => !isEmpty && Convert.ToBoolean(parameter.Value),
            _ => parameter.Value,
        };
    }

    private static void FillParameters(SqlQuery query, IList<SqlQueryParameter> parameters)
    {
        foreach (var parameter in parameters)
        {
            var existingParameter = query.Parameters.FirstOrDefault(p => p.Name.Equals(parameter.Name, StringComparison.OrdinalIgnoreCase));
            if (existingParameter != null)
            {
                existingParameter.Value = parameter.Value;
            }
        }
    }

    private SqlQueryExecutionException WrapDatabaseException(DbException exception, string connectionStringName)
    {
        // Log in the module so the full DbException (message + stack) stays in the platform log,
        // then throw without InnerException: the platform ApiErrorWrappingMiddleware returns
        // ex.InnerException.Message outside Development, which would otherwise return the raw
        // database message to any caller.
        logger.LogError(exception, "SQL query execution failed on connection string '{ConnectionStringName}'.", connectionStringName);
        return new SqlQueryExecutionException(GenericExecutionFailureMessage);
    }

    private static async Task TryRollbackAsync(DbTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync();
        }
        catch (InvalidOperationException)
        {
            // The query body may have already ended the transaction (COMMIT/ROLLBACK, DDL autocommit).
            // Swallow so the original exception from the query, if any, surfaces to the caller.
        }
    }

    /// <summary>
    /// Returns the command timeout (in seconds) from the SqlQueries.General.CommandTimeout setting.
    /// A missing or non-positive value falls back to the default: 0 would mean "wait indefinitely" in ADO.NET,
    /// which must not happen for a request-bound query that holds an open connection and transaction.
    /// </summary>
    protected virtual async Task<int> GetCommandTimeoutAsync()
    {
        var commandTimeout = settingsManager is null
            ? ModuleConstants.Settings.General.DefaultCommandTimeout
            : await settingsManager.GetValueAsync<int>(ModuleConstants.Settings.General.CommandTimeout);

        return commandTimeout > 0 ? commandTimeout : ModuleConstants.Settings.General.DefaultCommandTimeout;
    }

    private string GetDatabaseProvider()
    {
        return configuration.GetValue("DatabaseProvider", "SqlServer");
    }
}
