using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.MsSql;

/// <summary>What the login of an open session can reach outside its own database (FDW-10829).</summary>
/// <param name="OtherDatabases">It can open another user database or a linked server, or it may not see which databases there are.</param>
/// <param name="ServerRights">It holds a server permission that opens other databases, or may act as another login.</param>
/// <param name="Trustworthy">Its own database is TRUSTWORTHY, so a limit to that database does not hold.</param>
internal sealed record MsSqlSessionReach(bool OtherDatabases, bool ServerRights, bool Trustworthy)
{
    // Azure SQL Database (5) and SQL database in Fabric (12) reach no other database, and have none of the server views.
    private const string ReachText = """
        IF CAST(SERVERPROPERTY('EngineEdition') AS int) IN (5, 12)
            SELECT CAST(0 AS bit), CAST(0 AS bit), CAST(0 AS bit);
        ELSE
            SELECT
                CAST(CASE WHEN HAS_PERMS_BY_NAME(NULL, NULL, 'VIEW ANY DATABASE') = 0
                    OR EXISTS (SELECT 1 FROM sys.databases WHERE database_id > 4 AND database_id <> DB_ID() AND HAS_DBACCESS(name) = 1)
                    OR EXISTS (SELECT 1 FROM sys.servers WHERE is_linked = 1 AND is_data_access_enabled = 1)
                    THEN 1 ELSE 0 END AS bit),
                CAST(CASE WHEN EXISTS (SELECT 1 FROM sys.fn_my_permissions(NULL, 'SERVER') WHERE permission_name IN
                        ('CONTROL SERVER', 'IMPERSONATE ANY LOGIN', 'ALTER ANY LOGIN', 'ALTER ANY SERVER ROLE', 'ALTER ANY DATABASE', 'CREATE ANY DATABASE',
                         'CONNECT ANY DATABASE', 'ALTER ANY LINKED SERVER', 'EXTERNAL ACCESS ASSEMBLY', 'UNSAFE ASSEMBLY'))
                    OR EXISTS (SELECT 1 FROM sys.server_principals WHERE type IN ('S', 'U', 'E') AND name <> SUSER_SNAME()
                        AND HAS_PERMS_BY_NAME(QUOTENAME(name), 'LOGIN', 'IMPERSONATE') = 1)
                    THEN 1 ELSE 0 END AS bit),
                (SELECT is_trustworthy_on FROM sys.databases WHERE database_id = DB_ID());
        """;

    private const string ReachesText =
        "SELECT CAST(CASE WHEN HAS_DBACCESS(@database) = 1 OR (@serverRights = 1 AND DB_ID(@database) IS NOT NULL) THEN 1 ELSE 0 END AS bit)";

    /// <summary>Gets whether the login can reach another user database at all.</summary>
    public bool ReachesOut => OtherDatabases || ServerRights;

    /// <summary>Reads what the login of an open session reaches.</summary>
    internal static async Task<MsSqlSessionReach> Read(SqlConnection connection, int timeoutSeconds, CancellationToken cancellationToken)
    {
        var command = new SqlCommand(ReachText, connection) { CommandTimeout = timeoutSeconds };
        await using (command.ConfigureAwait(false))
        {
            var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await using (reader.ConfigureAwait(false))
            {
                await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                return new MsSqlSessionReach(reader.GetBoolean(0), reader.GetBoolean(1), reader.GetBoolean(2));
            }
        }
    }

    /// <summary>Reads whether the login can reach one database of the server by its name.</summary>
    internal async Task<bool> Reaches(string database, SqlConnection connection, int timeoutSeconds, CancellationToken cancellationToken)
    {
        var command = new SqlCommand(ReachesText, connection) { CommandTimeout = timeoutSeconds };
        await using (command.ConfigureAwait(false))
        {
            command.Parameters.Add(new SqlParameter("@database", System.Data.SqlDbType.NVarChar, 128) { Value = database });
            command.Parameters.Add(new SqlParameter("@serverRights", System.Data.SqlDbType.Bit) { Value = ServerRights });
            return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is true;
        }
    }

    // Listed as the login: with VIEW ANY DATABASE (public holds it) it sees every database it can reach, guest ones included; without it @canList is 0 and the caller refuses, because a guest database cannot be ruled out. Each name is then probed under the limit: a USE that opens is a database the limit fails to close, a USE refused with 916 is closed. The USE reverts when its EXEC ends, the batch always reverts the impersonation, and the cookie never leaves it. System databases (id 1-4) stay open to every login and are left out.
    private const string OpenableText = """
        DECLARE @open sysname, @canList bit = HAS_PERMS_BY_NAME(NULL, NULL, 'VIEW ANY DATABASE'), @cookie varbinary(8000), @name sysname, @use nvarchar(300);
        DECLARE @names TABLE (name sysname NOT NULL);
        IF @canList = 1
        BEGIN
            INSERT INTO @names (name) SELECT name FROM sys.databases
                WHERE database_id > 4 AND database_id <> DB_ID() AND HAS_DBACCESS(name) = 1;
            EXECUTE AS USER = USER_NAME() WITH COOKIE INTO @cookie;
            BEGIN TRY
                WHILE @open IS NULL AND EXISTS (SELECT 1 FROM @names)
                BEGIN
                    SELECT TOP 1 @name = name FROM @names ORDER BY name;
                    DELETE FROM @names WHERE name = @name;
                    BEGIN TRY
                        SET @use = N'USE ' + QUOTENAME(@name);
                        EXEC (@use);
                        SET @open = @name;
                    END TRY
                    BEGIN CATCH
                        IF ERROR_NUMBER() <> 916 THROW;
                    END CATCH;
                END
            END TRY
            BEGIN CATCH
                REVERT WITH COOKIE = @cookie;
                THROW;
            END CATCH;
            REVERT WITH COOKIE = @cookie;
        END
        SELECT @canList, @open;
        """;

    /// <summary>Reads whether the login can list the server's databases, and a user database the limited session could still open through guest (null when the limit holds).</summary>
    internal static async Task<(bool CanList, string? Openable)> OpenableOtherDatabase(SqlConnection connection, int timeoutSeconds, CancellationToken cancellationToken)
    {
        try
        {
            var command = new SqlCommand(OpenableText, connection) { CommandTimeout = timeoutSeconds };
            await using (command.ConfigureAwait(false))
            {
                var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                await using (reader.ConfigureAwait(false))
                {
                    await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                    return (reader.GetBoolean(0), reader.GetValue(1) as string);
                }
            }
        }
        catch
        {
            // The batch may have been stopped after EXECUTE AS and before REVERT, so the connection could still be impersonated.
            SqlConnection.ClearPool(connection);
            throw;
        }
    }
}
