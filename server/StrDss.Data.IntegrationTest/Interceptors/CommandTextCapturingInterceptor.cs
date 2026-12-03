using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace StrDss.Data.IntegrationTest.Interceptors;

/// <summary>
/// Records the SQL text of every reader command executed by Entity Framework Core.
/// </summary>
internal sealed class CommandTextCapturingInterceptor : DbCommandInterceptor
{
    private readonly List<string> _commandTexts = new();

    /// <summary>
    /// Gets the SQL text of each reader command executed, in execution order.
    /// </summary>
    public IReadOnlyList<string> CommandTexts => _commandTexts;

    /// <summary>
    /// Records the command text and lets the command run unchanged.
    /// </summary>
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        _commandTexts.Add(command.CommandText);
        return ValueTask.FromResult(result);
    }
}
