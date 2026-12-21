using System;

namespace VirtoCommerce.SqlQueries.Core.Exceptions;

public class SqlQueryExecutionException(string message, Exception innerException = null) : Exception(message, innerException);
