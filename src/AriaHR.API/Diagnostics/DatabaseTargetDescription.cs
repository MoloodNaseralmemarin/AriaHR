using Microsoft.Data.SqlClient;

namespace AriaHR.API.Diagnostics;

/// <summary>
/// Produces a safe, human readable description of the configured database target
/// for startup logs.
/// </summary>
/// <remarks>
/// Production troubleshooting needs to know which server/database an instance is
/// using, but credentials must never reach a log file. This helper therefore
/// returns only the server, database and login name.
/// </remarks>
public static class DatabaseTargetDescription
{
    public static string Describe(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return "(not configured)";
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);

            var server = string.IsNullOrWhiteSpace(builder.DataSource)
                ? "(no server)"
                : builder.DataSource;

            var database = string.IsNullOrWhiteSpace(builder.InitialCatalog)
                ? "(no database)"
                : builder.InitialCatalog;

            var login = builder.IntegratedSecurity
                ? "integrated"
                : string.IsNullOrWhiteSpace(builder.UserID)
                    ? "(no user)"
                    : builder.UserID;

            return $"{server}/{database} (login={login})";
        }
        catch (Exception)
        {
            return "(unparseable connection string)";
        }
    }
}
