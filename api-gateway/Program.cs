using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
var app = builder.Build();

var usersUrl = Environment.GetEnvironmentVariable("USERS_SERVICE_URL")
    ?? throw new Exception("Не задана переменная USERS_SERVICE_URL");
var transactionsUrl = Environment.GetEnvironmentVariable("TRANSACTIONS_SERVICE_URL")
    ?? throw new Exception("Не задана переменная TRANSACTIONS_SERVICE_URL");
var notificationUrl = Environment.GetEnvironmentVariable("NOTIFICATION_SERVICE_URL")
    ?? throw new Exception("Не задана переменная NOTIFICATION_SERVICE_URL");

// Берёт запрос от клиента, пересылает его нужному сервису и возвращает ответ обратно
async Task Proxy(HttpContext ctx, IHttpClientFactory factory, string baseUrl)
{
    var url = baseUrl + ctx.Request.Path + ctx.Request.QueryString;
    app.Logger.LogInformation("{Method} {Path} -> {Url}", ctx.Request.Method, ctx.Request.Path, url);

    var message = new HttpRequestMessage(new HttpMethod(ctx.Request.Method), url);
    if (ctx.Request.Method == "POST")
    {
        var body = await new StreamReader(ctx.Request.Body).ReadToEndAsync();
        message.Content = new StringContent(body, Encoding.UTF8, "application/json");
    }

    try
    {
        var response = await factory.CreateClient().SendAsync(message);
        var text = await response.Content.ReadAsStringAsync();
        ctx.Response.StatusCode = (int)response.StatusCode;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        await ctx.Response.WriteAsync(text);
    }
    catch (Exception)
    {
        ctx.Response.StatusCode = 502;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        await ctx.Response.WriteAsync("{\"error\":\"Сервис недоступен\"}");
    }
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "api-gateway" }));

string[] methods = { "GET", "POST" };
app.MapMethods("/users", methods, (HttpContext c, IHttpClientFactory f) => Proxy(c, f, usersUrl));
app.MapMethods("/users/{**rest}", methods, (HttpContext c, IHttpClientFactory f) => Proxy(c, f, usersUrl));
app.MapMethods("/transactions", methods, (HttpContext c, IHttpClientFactory f) => Proxy(c, f, transactionsUrl));
app.MapMethods("/transactions/{**rest}", methods, (HttpContext c, IHttpClientFactory f) => Proxy(c, f, transactionsUrl));
app.MapGet("/notifications", (HttpContext c, IHttpClientFactory f) => Proxy(c, f, notificationUrl));

app.Run();
