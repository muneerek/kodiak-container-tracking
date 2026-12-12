using System.Text.Json;
using System.Text.RegularExpressions;
using Npgsql;
namespace Kodiak.ContainerTracking.Api.Infrastructure;

// Invoked only as a local command-line task. No setup routes are exposed over HTTP.
public sealed record SetupRequest(string Action, string Host = "localhost", int Port = 5432,
    string UserName = "postgres", string Password = "", string Database = "postgres",
    string SslMode = "Prefer", string AdminName = "superadmin", string AdminPassword = "", bool SeedGeography = true, string? ConnectionString = null,
    string? BackupPath = null, string? PgDumpPath = null);
public static partial class SetupTasks
{
    public static async Task<object> BackupAsync(SetupRequest input)
    {
        if (string.IsNullOrWhiteSpace(input.PgDumpPath) || !File.Exists(input.PgDumpPath) ||
            string.IsNullOrWhiteSpace(input.BackupPath) || File.Exists(input.BackupPath))
            throw new ArgumentException("Select pg_dump.exe and a new backup file path.");
        var restore = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(input.PgDumpPath))!, "pg_restore.exe");
        if (!File.Exists(restore)) throw new ArgumentException("pg_restore.exe must be beside pg_dump.exe to verify the backup.");
        var settings = new NpgsqlConnectionStringBuilder(Connection(input));
        if (settings.Host?.Contains(',') == true) throw new ArgumentException("Upgrade backup requires a single PostgreSQL host.");
        async Task Run(string exe, params string[] args)
        {
            var info = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in args) info.ArgumentList.Add(arg);
            // Credentials are scoped to this child process, never command-line arguments or logs.
            info.Environment["PGPASSWORD"] = settings.Password;
            info.Environment["PGSSLMODE"] = settings.SslMode switch { SslMode.VerifyCA => "verify-ca", SslMode.VerifyFull => "verify-full", _ => settings.SslMode.ToString().ToLowerInvariant() };
            if (!string.IsNullOrWhiteSpace(settings.RootCertificate)) info.Environment["PGSSLROOTCERT"] = settings.RootCertificate;
            info.Environment["PGCONNECT_TIMEOUT"] = "15";
            using var process = System.Diagnostics.Process.Start(info)!;
            var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(12));
            try { await process.WaitForExitAsync(timeout.Token); } catch { process.Kill(true); throw new ArgumentException("PostgreSQL backup timed out. No application files were replaced."); }
            await stdout; await stderr;
            if (process.ExitCode != 0) throw new ArgumentException("PostgreSQL backup/verification failed. Check client/server version compatibility, backup space, database permissions and TLS settings. No application files were replaced.");
        }
        await Run(input.PgDumpPath, "--no-password", "--format=custom", "--file", input.BackupPath,
            "--host", settings.Host!, "--port", settings.Port.ToString(), "--username", settings.Username!, "--dbname", settings.Database!);
        if (new FileInfo(input.BackupPath).Length == 0) throw new ArgumentException("PostgreSQL produced an empty backup.");
        await Run(restore, "--list", input.BackupPath);
        return new { ok = true };
    }
    public static string Connection(SetupRequest input)
    {
        if (!string.IsNullOrWhiteSpace(input.ConnectionString)) return new NpgsqlConnectionStringBuilder(input.ConnectionString) { IncludeErrorDetail=false, Pooling=false, Timeout=10, CommandTimeout=120 }.ConnectionString;
        if (string.IsNullOrWhiteSpace(input.Host) || input.Port is < 1 or > 65535 || string.IsNullOrWhiteSpace(input.UserName))
            throw new ArgumentException("Enter a database host, port and username.");
        if (!Enum.TryParse<SslMode>(input.SslMode, true, out var ssl) || !Enum.IsDefined(ssl))
            throw new ArgumentException("Select a valid PostgreSQL TLS mode.");
        return new NpgsqlConnectionStringBuilder { Host=input.Host, Port=input.Port, Username=input.UserName,
            Password=input.Password, Database=input.Database, SslMode=ssl, Timeout=10, CommandTimeout=120,
            IncludeErrorDetail=false, Pooling=false }.ConnectionString;
    }
    public static void ValidateNewDatabase(string database)
    {
        if (!DatabaseName().IsMatch(database) || database is "postgres" or "template0" or "template1")
            throw new ArgumentException("Use a new database name with 1-48 lowercase letters, digits or underscores, beginning with a letter.");
    }
    public static async Task<object> ConnectAsync(SetupRequest input)
    {
        if (input.Action is not ("test" or "list" or "create" or "connection" or "connection-details" or "select-database")) throw new ArgumentException("Unknown setup task.");
        if (input.Action=="connection-details") {
            var settings=new NpgsqlConnectionStringBuilder(Connection(input));
            return new {ok=true,host=settings.Host,port=settings.Port,userName=settings.Username,database=settings.Database};
        }
        if (input.Action=="select-database") {
            if(string.IsNullOrWhiteSpace(input.Database)) throw new ArgumentException("Select an existing application database.");
            return new {ok=true,connectionString=new NpgsqlConnectionStringBuilder(Connection(input)){Database=input.Database}.ConnectionString};
        }
        if (input.Action=="connection") return new {ok=true,connectionString=Connection(input)};
        var admin=input with { Database="postgres" };
        await using var connection=new NpgsqlConnection(Connection(input.Action=="create"?admin:input));
        await connection.OpenAsync();
        if (input.Action=="test") return new { ok=true, version=connection.PostgreSqlVersion.ToString() };
        if (input.Action=="list") {
            await using var cmd=new NpgsqlCommand("SELECT datname FROM pg_database WHERE NOT datistemplate AND has_database_privilege(datname, 'CONNECT') ORDER BY datname",connection);
            await using var reader=await cmd.ExecuteReaderAsync();var names=new List<string>();
            while(await reader.ReadAsync()) names.Add(reader.GetString(0));return new {ok=true,databases=names};
        }
        ValidateNewDatabase(input.Database);
        var role=input.Database+"_app";
        await using(var exists=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname=@db) OR EXISTS(SELECT 1 FROM pg_roles WHERE rolname=@role)",connection)) {
            exists.Parameters.AddWithValue("db",input.Database);exists.Parameters.AddWithValue("role",role);
            if ((bool)(await exists.ExecuteScalarAsync())!) throw new ArgumentException("This database or its application role already exists. Select another name or connect to the existing database using its application credentials.");
        }
        var password=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(36));
        // Identifiers are strictly validated; generated passwords contain only base64 characters.
        await using(var cmd=new NpgsqlCommand($"CREATE ROLE \"{role}\" LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE",connection)) await cmd.ExecuteNonQueryAsync();
        try {
            await using var cmd=new NpgsqlCommand($"CREATE DATABASE \"{input.Database}\" OWNER \"{role}\" TEMPLATE template0 ENCODING 'UTF8'",connection);
            await cmd.ExecuteNonQueryAsync();
        } catch {
            await using var cleanup=new NpgsqlCommand($"DROP ROLE \"{role}\"",connection);await cleanup.ExecuteNonQueryAsync();throw;
        }
        return new {ok=true,connectionString=Connection(input with {UserName=role,Password=password}),userName=role,password};
    }
    public static string SafeError(Exception exception) => exception switch {
        ArgumentException e => e.Message,
        Kodiak.ContainerTracking.Business.Exceptions.BusinessException e => e.Message,
        PostgresException e => $"PostgreSQL rejected the operation ({e.SqlState}). Check credentials, database ownership and CREATE DATABASE/CREATE ROLE permissions.",
        NpgsqlException => "Cannot connect to PostgreSQL. Check the host, port, TLS setting, firewall and server availability.",
        _ => "Database setup failed. Check database availability and permissions. Existing databases were not deleted."
    };
    public static readonly JsonSerializerOptions JsonOptions=new(JsonSerializerDefaults.Web);
    [GeneratedRegex("^[a-z][a-z0-9_]{0,47}$",RegexOptions.CultureInvariant)]
    private static partial Regex DatabaseName();
}
