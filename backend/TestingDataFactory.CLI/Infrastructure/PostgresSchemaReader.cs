using System.Data;
using Npgsql;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Configuration;
using TestingDataFactory.Core.SchemaImport;

namespace TestingDataFactory.CLI.Infrastructure;

internal sealed class PostgresSchemaReader(CliConfiguration configuration) : IDatabaseSchemaReader
{
    public async Task<DatabaseSchema> ReadAsync(string connectionProfile, string schema, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(connectionProfile) || connectionProfile.IndexOfAny([':', '=', ';']) >= 0)
            throw new CliInputException("--connection", "Укажите имя профиля, а не строку подключения.");
        if (string.IsNullOrWhiteSpace(schema)) throw new CliInputException("--schema", "Имя схемы не может быть пустым.");
        var connectionString = configuration.Values[$"connections:{connectionProfile}:connectionString"];
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new CliInputException("--connection", "Профиль подключения отсутствует или пуст.");
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(settings.Host))
                throw new CliInputException("--connection", "В настройках подключения не указан Host.");
        }
        catch (ArgumentException) { throw new CliInputException("--connection", "Некорректные настройки подключения."); }
        try
        {
            await using var dataSource = NpgsqlDataSource.Create(connectionString);
            await using var connection = await dataSource.OpenConnectionAsync(token);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
            await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
                await readOnly.ExecuteNonQueryAsync(token);
            await using var command = new NpgsqlCommand(MetadataSql, connection, transaction);
            command.Parameters.AddWithValue("schema", schema);
            await using var reader = await command.ExecuteReaderAsync(token);
            var columns = new Dictionary<string, List<DatabaseColumn>>(StringComparer.Ordinal);
            var constraints = new Dictionary<string, List<DatabaseConstraint>>(StringComparer.Ordinal);
            while (await reader.ReadAsync(token))
            {
                var table = reader.GetString(0);
                if (!columns.TryGetValue(table, out var fields))
                {
                    columns.Add(table, fields = []);
                    constraints.Add(table, []);
                }
                if (reader.IsDBNull(1)) continue;
                fields.Add(new(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetBoolean(4),
                    reader.IsDBNull(5) ? null : reader.GetInt32(5), reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    reader.IsDBNull(7) ? null : reader.GetInt32(7)));
            }
            await reader.NextResultAsync(token);
            while (await reader.ReadAsync(token))
            {
                if (!constraints.TryGetValue(reader.GetString(0), out var entries)) continue;
                entries.Add(new(reader.GetString(1), reader.GetString(2), reader.GetFieldValue<string[]>(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.GetFieldValue<string[]>(6), reader.GetBoolean(7)));
            }
            return new(schema, columns.Select(pair => new DatabaseTable(pair.Key, pair.Value, constraints[pair.Key])).ToArray());
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception exception) when (exception is NpgsqlException or IOException or TimeoutException or ArgumentException)
        {
            // Не передаём сообщение провайдера: оно может содержать строку подключения и секреты.
            throw new CliOutputException("PostgreSQL", "Не удалось подключиться или прочитать метаданные. Проверьте настройки подключения и права доступа.");
        }
    }

    private const string MetadataSql = """
        SELECT r.relname, a.attname, tn.nspname, t.typname, a.attnotnull OR t.typnotnull,
               CASE WHEN t.typname IN ('varchar','bpchar') AND a.atttypmod >= 4 THEN a.atttypmod-4 END,
               CASE WHEN t.typname='numeric' AND a.atttypmod >= 4
                    THEN ((a.atttypmod-4) & 2047) - CASE WHEN ((a.atttypmod-4) & 2047) >= 1024 THEN 2048 ELSE 0 END END,
               CASE WHEN t.typname='numeric' AND a.atttypmod >= 4 THEN ((a.atttypmod-4)>>16) & 65535 END
        FROM pg_catalog.pg_class r
        JOIN pg_catalog.pg_namespace n ON n.oid=r.relnamespace
        LEFT JOIN pg_catalog.pg_attribute a ON a.attrelid=r.oid AND a.attnum>0 AND NOT a.attisdropped
        LEFT JOIN pg_catalog.pg_type t ON t.oid=a.atttypid
        LEFT JOIN pg_catalog.pg_namespace tn ON tn.oid=t.typnamespace
        WHERE n.nspname=@schema AND r.relkind IN ('r','p')
        ORDER BY r.relname COLLATE "C", a.attnum;

        SELECT r.relname, c.conname, c.contype::text,
               ARRAY(SELECT a.attname::text FROM unnest(c.conkey) WITH ORDINALITY AS k(num,pos)
                     JOIN pg_catalog.pg_attribute a ON a.attrelid=r.oid AND a.attnum=k.num ORDER BY k.pos),
               rn.nspname::text, rr.relname::text,
               ARRAY(SELECT a.attname::text FROM unnest(c.confkey) WITH ORDINALITY AS k(num,pos)
                     JOIN pg_catalog.pg_attribute a ON a.attrelid=c.confrelid AND a.attnum=k.num ORDER BY k.pos), false
        FROM pg_catalog.pg_constraint c
        JOIN pg_catalog.pg_class r ON r.oid=c.conrelid
        JOIN pg_catalog.pg_namespace n ON n.oid=r.relnamespace
        LEFT JOIN pg_catalog.pg_class rr ON rr.oid=c.confrelid
        LEFT JOIN pg_catalog.pg_namespace rn ON rn.oid=rr.relnamespace
        WHERE n.nspname=@schema AND r.relkind IN ('r','p') AND c.contype IN ('p','u','f')
        UNION ALL
        SELECT r.relname, ir.relname, 'u',
               ARRAY(SELECT a.attname::text FROM unnest(i.indkey::smallint[]) WITH ORDINALITY AS k(num,pos)
                     JOIN pg_catalog.pg_attribute a ON a.attrelid=r.oid AND a.attnum=k.num
                     WHERE k.pos<=i.indnkeyatts ORDER BY k.pos),
               NULL, NULL, ARRAY[]::text[], i.indpred IS NOT NULL OR i.indexprs IS NOT NULL
        FROM pg_catalog.pg_index i
        JOIN pg_catalog.pg_class r ON r.oid=i.indrelid
        JOIN pg_catalog.pg_class ir ON ir.oid=i.indexrelid
        JOIN pg_catalog.pg_namespace n ON n.oid=r.relnamespace
        WHERE n.nspname=@schema AND r.relkind IN ('r','p') AND i.indisunique AND i.indisvalid
          AND NOT EXISTS (SELECT 1 FROM pg_catalog.pg_constraint c WHERE c.conindid=i.indexrelid AND c.contype IN ('p','u'))
        ORDER BY 1,2;
        """;
}
