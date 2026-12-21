using System;

namespace VirtoCommerce.SqlQueries.Core.Exceptions;

public class ConnectionStringValidationException(string message) : ArgumentException(message);
