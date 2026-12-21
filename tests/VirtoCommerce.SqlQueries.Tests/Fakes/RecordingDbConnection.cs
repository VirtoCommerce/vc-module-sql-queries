using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class RecordingDbConnection : DbConnection
{
    public const string SimulatedOpenFailureMessage = "Login failed for user 'ro-secret'.";

    private ConnectionState _state = ConnectionState.Closed;
    private readonly List<FakeDbTransaction> _transactions = [];

    public RecordingDbCommand LastCommand { get; private set; }
    public IReadOnlyList<FakeDbTransaction> Transactions => _transactions;

    public bool ThrowOnExecute { get; set; }
    public bool ThrowOnRollback { get; set; }
    public bool ThrowOnOpen { get; set; }

    [AllowNull]
    public override string ConnectionString { get; set; } = "Server=fake";
    public override string Database => "fake";
    public override string DataSource => "fake";
    public override string ServerVersion => "1.0";
    public override ConnectionState State => _state;

    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();

    public override void Open()
    {
        if (ThrowOnOpen)
        {
            throw new FakeDbException(SimulatedOpenFailureMessage);
        }

        _state = ConnectionState.Open;
    }

    public override Task OpenAsync(CancellationToken cancellationToken)
    {
        if (ThrowOnOpen)
        {
            throw new FakeDbException(SimulatedOpenFailureMessage);
        }

        _state = ConnectionState.Open;
        return Task.CompletedTask;
    }

    public override void Close() => _state = ConnectionState.Closed;

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        var transaction = new FakeDbTransaction(this, isolationLevel) { ThrowOnRollback = ThrowOnRollback };
        _transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand()
    {
        LastCommand = new RecordingDbCommand { Connection = this, ThrowOnExecute = ThrowOnExecute };
        return LastCommand;
    }
}
