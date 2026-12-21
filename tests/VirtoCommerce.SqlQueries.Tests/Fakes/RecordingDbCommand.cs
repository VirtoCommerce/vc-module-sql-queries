using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class RecordingDbCommand : DbCommand
{
    public const string SimulatedDatabaseErrorMessage = "Simulated query failure. Login failed for user 'secret'.";


    public override int CommandTimeout { get; set; } = 30;

    [AllowNull]
    public override string CommandText { get; set; } = string.Empty;
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    public bool ThrowOnExecute { get; set; }
    protected override DbConnection DbConnection { get; set; }
    protected override DbParameterCollection DbParameterCollection => throw new NotSupportedException();
    protected override DbTransaction DbTransaction { get; set; }

    public override void Cancel() { }
    public override int ExecuteNonQuery() => 0;
    public override object ExecuteScalar() => null;
    public override void Prepare() { }

    protected override DbParameter CreateDbParameter() => throw new NotSupportedException();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        if (ThrowOnExecute)
        {
            throw new FakeDbException(SimulatedDatabaseErrorMessage);
        }

        var table = new DataTable();
        table.Columns.Add("Value", typeof(int));
        table.Rows.Add(1);
        return table.CreateDataReader();
    }
}
