using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class RecordingDbConnection : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;
    private readonly List<FakeDbTransaction> _transactions = [];

    public RecordingDbCommand LastCommand { get; private set; }
    public IReadOnlyList<FakeDbTransaction> Transactions => _transactions;

    public bool ThrowOnExecute { get; set; }
    public bool ThrowOnRollback { get; set; }

    [AllowNull]
    public override string ConnectionString { get; set; } = "Server=fake";
    public override string Database => "fake";
    public override string DataSource => "fake";
    public override string ServerVersion => "1.0";
    public override ConnectionState State => _state;

    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
    public override void Open() => _state = ConnectionState.Open;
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
