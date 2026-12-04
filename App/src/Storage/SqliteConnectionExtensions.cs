namespace Markwardt.SteamCurator;

/// <summary>Short forms of the work done with an account's database.</summary>
internal static class SqliteConnectionExtensions
{
    extension(SqliteConnection connection)
    {
        /// <summary>Runs statements that give no rows.</summary>
        /// <param name="sql">The statements.</param>
        /// <param name="values">The values of $0, $1 and so on in the statements.</param>
        /// <returns>The number of rows changed.</returns>
        public int Execute(string sql, ReadOnlySpan<object> values = default)
        {
            using SqliteCommand command = connection.Command(sql, values);
            return command.ExecuteNonQuery();
        }

        /// <summary>Reads the first value of the first row.</summary>
        /// <param name="sql">The query.</param>
        /// <param name="values">The values of $0, $1 and so on in the query.</param>
        /// <returns>The value, or null if there is no row.</returns>
        public object? Scalar(string sql, ReadOnlySpan<object> values = default)
        {
            using SqliteCommand command = connection.Command(sql, values);
            return command.ExecuteScalar();
        }

        /// <summary>Reads every row.</summary>
        /// <typeparam name="T">What a row is read as.</typeparam>
        /// <param name="sql">The query.</param>
        /// <param name="read">Reads one row.</param>
        /// <param name="values">The values of $0, $1 and so on in the query.</param>
        /// <returns>The rows.</returns>
        public List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, ReadOnlySpan<object> values = default)
        {
            using SqliteCommand command = connection.Command(sql, values);
            using SqliteDataReader reader = command.ExecuteReader();
            List<T> rows = [];
            while (reader.Read())
            {
                rows.Add(read(reader));
            }

            return rows;
        }

        /// <summary>Does work whose changes are kept all together or not at all.</summary>
        /// <param name="work">The work.</param>
        public void Transact(Action work)
        {
            using SqliteTransaction transaction = connection.BeginTransaction();
            work();
            transaction.Commit();
        }

        /// <summary>Reads a note about the database.</summary>
        /// <param name="key">What it is about.</param>
        /// <returns>The note, or null if there is none.</returns>
        public string? Meta(string key)
            => connection.Scalar("SELECT value FROM meta WHERE key = $0", [key]) as string;

        /// <summary>Writes a note about the database.</summary>
        /// <param name="key">What it is about.</param>
        /// <param name="value">The note.</param>
        public void SetMeta(string key, string value)
            => connection.Execute(
                "INSERT INTO meta (key, value) VALUES ($0, $1) ON CONFLICT (key) DO UPDATE SET value = excluded.value WHERE value <> excluded.value",
                [key, value]);

        /// <summary>Reads a value kept whole as JSON.</summary>
        /// <typeparam name="T">The value's type.</typeparam>
        /// <param name="name">The value's name.</param>
        /// <param name="options">How it was written.</param>
        /// <param name="isWhole">Tells whether nothing is missing from it, as JSON can put a null wherever the types say there is none.</param>
        /// <returns>The value, or null if none is kept.</returns>
        /// <exception cref="InvalidDataException">What is kept cannot be read.</exception>
        public T? Document<T>(string name, JsonSerializerOptions options, Func<T, bool> isWhole)
            where T : class
        {
            if (connection.Scalar("SELECT json FROM documents WHERE name = $0", [name]) is not string json)
            {
                return null;
            }

            string damaged = $"The saved {name} are damaged, in {connection.DataSource}";
            try
            {
                return JsonSerializer.Deserialize<T>(json, options) is T value && isWhole(value) ? value : throw new InvalidDataException(damaged);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(damaged, exception);
            }
        }

        /// <summary>Keeps a value whole as JSON, in place of any of the same name.</summary>
        /// <typeparam name="T">The value's type.</typeparam>
        /// <param name="name">The value's name.</param>
        /// <param name="value">The value.</param>
        /// <param name="options">How to write it.</param>
        public void SetDocument<T>(string name, T value, JsonSerializerOptions options)
            => connection.Execute(
                "INSERT INTO documents (name, json) VALUES ($0, $1) ON CONFLICT (name) DO UPDATE SET json = excluded.json WHERE json <> excluded.json",
                [name, JsonSerializer.Serialize(value, options)]);

        private SqliteCommand Command(string sql, ReadOnlySpan<object> values)
        {
            SqliteCommand command = connection.CreateCommand();
            command.CommandText = sql;
            for (int index = 0; index < values.Length; index++)
            {
                command.Parameters.AddWithValue($"${index}", values[index]);
            }

            return command;
        }
    }

    extension(IAccountDatabases databases)
    {
        /// <summary>Works with an account's database, giving nothing back.</summary>
        /// <param name="account">The account name.</param>
        /// <param name="work">The work.</param>
        /// <param name="cancellation">Abandons waiting to start the work.</param>
        /// <returns>A task that completes when the work is done.</returns>
        public Task Run(string account, Action<SqliteConnection> work, CancellationToken cancellation = default)
            => databases.Run(
                account,
                connection =>
                {
                    work(connection);
                    return true;
                },
                cancellation);

        /// <summary>Brings into an account's database, once, what an earlier version of the app saved of it elsewhere.</summary>
        /// <typeparam name="T">What was saved.</typeparam>
        /// <param name="account">The account name.</param>
        /// <param name="name">What is being brought in.</param>
        /// <param name="read">Reads what was saved. Should it fail, the next call tries again.</param>
        /// <param name="write">Writes it to the database.</param>
        /// <param name="cancellation">Abandons the work.</param>
        /// <returns>A task that completes when it is in the database.</returns>
        public async Task Import<T>(string account, string name, Func<Task<T>> read, Action<SqliteConnection, T> write, CancellationToken cancellation = default)
        {
            string key = $"imported:{name}";
            if (await databases.Run(account, x => x.Meta(key) is not null, cancellation))
            {
                return;
            }

            T earlier = await read();
            await databases.Run(
                account,
                connection => connection.Transact(() =>
                {
                    // Another call may have done it meanwhile, and what has changed since must not be undone.
                    if (connection.Meta(key) is null)
                    {
                        write(connection, earlier);
                        connection.SetMeta(key, "yes");
                    }
                }),
                cancellation);
        }
    }
}
