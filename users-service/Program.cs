using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Строка подключения к базе берётся из настроек (environment), а не из кода
var connString = Environment.GetEnvironmentVariable("DB_CONNECTION")
    ?? throw new Exception("Не задана переменная DB_CONNECTION");

// База запускается не мгновенно, поэтому пробуем подключиться до 30 раз
for (var attempt = 1; attempt <= 30; attempt++)
{
    try
    {
        await using var conn = new NpgsqlConnection(connString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "CREATE TABLE IF NOT EXISTS users (id SERIAL PRIMARY KEY, name TEXT NOT NULL, email TEXT UNIQUE NOT NULL)", conn);
        await cmd.ExecuteNonQueryAsync();
        app.Logger.LogInformation("Таблица users готова");
        break;
    }
    catch (Exception)
    {
        app.Logger.LogInformation("База ещё не готова, попытка {Attempt} из 30", attempt);
        await Task.Delay(2000);
    }
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "users-service" }));

// Создать пользователя
app.MapPost("/users", async (UserRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Email))
        return Results.BadRequest(new { error = "Нужны поля name и email" });

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand(
        "INSERT INTO users (name, email) VALUES (@n, @e) RETURNING id", conn);
    cmd.Parameters.AddWithValue("n", req.Name);
    cmd.Parameters.AddWithValue("e", req.Email);
    try
    {
        var id = (int)(await cmd.ExecuteScalarAsync())!;
        app.Logger.LogInformation("Создан пользователь id={Id} name={Name}", id, req.Name);
        return Results.Created($"/users/{id}", new User(id, req.Name, req.Email));
    }
    catch (PostgresException ex) when (ex.SqlState == "23505")
    {
        return Results.Conflict(new { error = "Пользователь с таким email уже есть" });
    }
});

// Список пользователей
app.MapGet("/users", async () =>
{
    var users = new List<User>();
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand("SELECT id, name, email FROM users ORDER BY id", conn);
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
        users.Add(new User(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
    return Results.Ok(users);
});

// Один пользователь по id
app.MapGet("/users/{id:int}", async (int id) =>
{
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand("SELECT id, name, email FROM users WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);
    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        app.Logger.LogInformation("Пользователь id={Id} не найден", id);
        return Results.NotFound(new { error = "Пользователь не найден" });
    }
    return Results.Ok(new User(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
});

app.Run();

record UserRequest(string? Name, string? Email);
record User(int Id, string Name, string Email);
