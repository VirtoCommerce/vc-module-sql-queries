using System.Data.Common;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class FakeDbException(string message) : DbException(message);
