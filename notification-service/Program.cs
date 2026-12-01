var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var history = new List<Notification>(); // последние 50 уведомлений хранятся в памяти

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "notification-service" }));

// Получить уведомление и "отправить" его (на самом деле просто пишем в лог)
app.MapPost("/notify", (NotifyRequest req) =>
{
    lock (history)
    {
        history.Add(new Notification(req.UserId, req.Message ?? ""));
        if (history.Count > 50) history.RemoveAt(0);
    }
    app.Logger.LogInformation("УВЕДОМЛЕНИЕ: {Message}", req.Message);
    return Results.Created("/notifications", new { status = "sent" });
});

app.MapGet("/notifications", () =>
{
    List<Notification> copy;
    lock (history) { copy = history.ToList(); }
    return Results.Ok(copy);
});

app.Run();

record NotifyRequest(int UserId, string? Message);
record Notification(int UserId, string Message);
