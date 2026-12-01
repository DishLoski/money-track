using System.Net;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
var app = builder.Build();

var connString = Environment.GetEnvironmentVariable("DB_CONNECTION")
    ?? throw new Exception("Не задана переменная DB_CONNECTION");
var usersUrl = Environment.GetEnvironmentVariable("USERS_SERVICE_URL")
    ?? throw new Exception("Не задана переменная USERS_SERVICE_URL");
var notificationUrl = Environment.GetEnvironmentVariable("NOTIFICATION_SERVICE_URL")
    ?? throw new Exception("Не задана переменная NOTIFICATION_SERVICE_URL");

for (var attempt = 1; attempt <= 30; attempt++)
{
    try
    {
        await using var conn = new NpgsqlConnection(connString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            CREATE TABLE IF NOT EXISTS transactions (
                id SERIAL PRIMARY KEY,
                user_id INTEGER NOT NULL,
                type TEXT NOT NULL CHECK (type IN ('income', 'expense')),
                amount NUMERIC(12, 2) NOT NULL CHECK (amount > 0),
                category TEXT,
                created_at TIMESTAMP DEFAULT NOW())", conn);
        await cmd.ExecuteNonQueryAsync();
        app.Logger.LogInformation("Таблица transactions готова");
        break;
    }
    catch (Exception)
    {
        app.Logger.LogInformation("База ещё не готова, попытка {Attempt} из 30", attempt);
        await Task.Delay(2000);
    }
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "transactions-service" }));

// Добавить доход или расход
app.MapPost("/transactions", async (TxRequest req, IHttpClientFactory factory) =>
{
    if (req.UserId <= 0 || (req.Type != "income" && req.Type != "expense"))
        return Results.BadRequest(new { error = "Нужны userId (число) и type (income или expense)" });
    if (req.Amount <= 0)
        return Results.BadRequest(new { error = "amount должен быть больше нуля" });

    var http = factory.CreateClient();

    // 1) HTTP-запрос к users-service: есть ли такой пользователь?
    HttpResponseMessage userResp;
    try
    {
        userResp = await http.GetAsync($"{usersUrl}/users/{req.UserId}");
    }
    catch (Exception)
    {
        app.Logger.LogError("users-service недоступен");
        return Results.Json(new { error = "users-service недоступен" }, statusCode: 503);
    }
    if (userResp.StatusCode == HttpStatusCode.NotFound)
        return Results.NotFound(new { error = "Пользователь не найден" });

    // 2) Сохраняем транзакцию в PostgreSQL
    var category = string.IsNullOrWhiteSpace(req.Category) ? "other" : req.Category;
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand(
        "INSERT INTO transactions (user_id, type, amount, category) VALUES (@u, @t, @a, @c) RETURNING id", conn);
    cmd.Parameters.AddWithValue("u", req.UserId);
    cmd.Parameters.AddWithValue("t", req.Type!);
    cmd.Parameters.AddWithValue("a", req.Amount);
    cmd.Parameters.AddWithValue("c", category);
    var id = (int)(await cmd.ExecuteScalarAsync())!;
    var tx = new Tx(id, req.UserId, req.Type!, req.Amount, category);
    app.Logger.LogInformation("Сохранена транзакция id={Id} user={User} {Type} {Amount}", id, req.UserId, req.Type, req.Amount);

    // 3) HTTP-запрос к notification-service (если он не работает, транзакция всё равно сохранена)
    try
    {
        await http.PostAsJsonAsync($"{notificationUrl}/notify", new
        {
            userId = req.UserId,
            message = $"Пользователь {req.UserId}: {req.Type} {req.Amount} ({category})"
        });
    }
    catch (Exception)
    {
        app.Logger.LogWarning("notification-service недоступен, уведомление пропущено");
    }

    return Results.Created($"/transactions/{id}", tx);
});

// Список транзакций (можно указать ?userId=1)
app.MapGet("/transactions", async (int? userId) =>
{
    var list = new List<Tx>();
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    var sql = "SELECT id, user_id, type, amount, category FROM transactions"
              + (userId.HasValue ? " WHERE user_id = @u" : "") + " ORDER BY id";
    await using var cmd = new NpgsqlCommand(sql, conn);
    if (userId.HasValue) cmd.Parameters.AddWithValue("u", userId.Value);
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
        list.Add(new Tx(reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2),
                        reader.GetDecimal(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
    return Results.Ok(list);
});

// Баланс пользователя
app.MapGet("/transactions/balance/{userId:int}", async (int userId) =>
{
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand(@"
        SELECT COALESCE(SUM(CASE WHEN type = 'income' THEN amount END), 0),
               COALESCE(SUM(CASE WHEN type = 'expense' THEN amount END), 0)
        FROM transactions WHERE user_id = @u", conn);
    cmd.Parameters.AddWithValue("u", userId);
    await using var reader = await cmd.ExecuteReaderAsync();
    await reader.ReadAsync();
    var income = reader.GetDecimal(0);
    var expense = reader.GetDecimal(1);
    return Results.Ok(new { userId, income, expense, balance = income - expense });
});

// Одна транзакция по id
app.MapGet("/transactions/{id:int}", async (int id) =>
{
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand(
        "SELECT id, user_id, type, amount, category FROM transactions WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);
    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
        return Results.NotFound(new { error = "Транзакция не найдена" });
    return Results.Ok(new Tx(reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2),
                             reader.GetDecimal(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
});

app.Run();

record TxRequest(int UserId, string? Type, decimal Amount, string? Category);
record Tx(int Id, int UserId, string Type, decimal Amount, string? Category);
