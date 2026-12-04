using System;
using System.Data;
using System.Data.Common;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class FakeDbTransaction(DbConnection connection, IsolationLevel isolationLevel) : DbTransaction
{
    public override IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection DbConnection => connection;

    public bool Committed { get; private set; }
    public bool RolledBack { get; private set; }
    public bool ThrowOnRollback { get; set; }

    public override void Commit() => Committed = true;

    public override void Rollback()
    {
        if (ThrowOnRollback)
        {
            throw new InvalidOperationException("Transaction has already completed.");
        }

        RolledBack = true;
    }
}
