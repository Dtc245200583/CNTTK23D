using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var databaseDirectory = Path.Combine(builder.Environment.ContentRootPath, "app_data");
Directory.CreateDirectory(databaseDirectory);

var databaseFile = builder.Configuration["Database:FileName"] ?? "support-week2.db";
if (Path.GetFileName(databaseFile) != databaseFile)
    throw new InvalidOperationException("Database:FileName chỉ được là tên file, không được chứa đường dẫn.");

var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(databaseDirectory, databaseFile),
    ForeignKeys = true
}.ToString();

builder.Services.AddDbContext<TicketDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<TicketRepository>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));

var app = builder.Build();

// Tuần 2 dùng EnsureCreated để máy mới chạy được ngay, không cần cài công cụ migration riêng.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TicketDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.MapGet("/", () => Results.Ok(new { message = "Support.Api Tuần 2 đang chạy.", storage = "SQLite" }));

app.MapGet("/health/database", async (TicketDbContext db, CancellationToken cancellationToken) =>
{
    var connected = await db.Database.CanConnectAsync(cancellationToken);
    return connected
        ? Results.Ok(new { status = "healthy", provider = "SQLite" })
        : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Không kết nối được cơ sở dữ liệu.");
});

app.MapPost("/tickets", async (CreateTicketRequest request, TicketRepository repository, CancellationToken cancellationToken) =>
{
    var errors = new Dictionary<string, string[]>();
    if (request.RequesterId == Guid.Empty) errors["requesterId"] = ["RequesterId không được để trống."];
    if (string.IsNullOrWhiteSpace(request.RequesterName) || request.RequesterName.Trim().Length > 120)
        errors["requesterName"] = ["Tên người gửi là bắt buộc và tối đa 120 ký tự."];
    if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Trim().Length > 200)
        errors["subject"] = ["Tiêu đề là bắt buộc và tối đa 200 ký tự."];
    if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 10_000)
        errors["description"] = ["Nội dung là bắt buộc và tối đa 10000 ký tự."];
    if (request.Priority.HasValue && !Enum.IsDefined(request.Priority.Value))
        errors["priority"] = ["Mức ưu tiên phải là Low, Normal, High hoặc Urgent."];
    if (errors.Count > 0)
        return Results.BadRequest(new ApiError("INVALID_TICKET", "Thông tin ticket không hợp lệ.", errors));

    var ticket = await repository.CreateAsync(request, cancellationToken);
    return Results.Created($"/tickets/{ticket.Id}", ticket);
});

app.MapGet("/tickets", async (
    string? status,
    string? priority,
    string? q,
    int? page,
    int? pageSize,
    TicketRepository repository,
    CancellationToken cancellationToken) =>
{
    if (!TryParseEnum<TicketStatus>(status, out var parsedStatus))
        return Results.BadRequest(new ApiError("INVALID_STATUS", "Status phải là New, Assigned, InProgress hoặc Resolved."));
    if (!TryParseEnum<TicketPriority>(priority, out var parsedPriority))
        return Results.BadRequest(new ApiError("INVALID_PRIORITY", "Priority phải là Low, Normal, High hoặc Urgent."));

    var currentPage = Math.Clamp(page ?? 1, 1, 100_000);
    var size = Math.Clamp(pageSize ?? 20, 1, 100);
    var result = await repository.ListAsync(
        status: parsedStatus,
        priority: parsedPriority,
        query: q,
        page: currentPage,
        pageSize: size,
        cancellationToken: cancellationToken);

    return Results.Ok(result);
});

app.MapGet("/tickets/{id:guid}", async (Guid id, TicketRepository repository, CancellationToken cancellationToken) =>
{
    var ticket = await repository.FindAsync(id, cancellationToken);
    return ticket is null
        ? Results.NotFound(new ApiError("TICKET_NOT_FOUND", $"Không tìm thấy ticket {id}."))
        : Results.Ok(ticket);
});

app.MapGet("/users/{userId:guid}/tickets", async (
    Guid userId,
    int? page,
    int? pageSize,
    TicketRepository repository,
    CancellationToken cancellationToken) =>
{
    var currentPage = Math.Clamp(page ?? 1, 1, 100_000);
    var size = Math.Clamp(pageSize ?? 20, 1, 100);
    var result = await repository.ListAsync(
        requesterId: userId,
        page: currentPage,
        pageSize: size,
        cancellationToken: cancellationToken);
    return Results.Ok(result);
});

app.MapGet("/tickets/{id:guid}/history", async (Guid id, TicketRepository repository, CancellationToken cancellationToken) =>
{
    var history = await repository.GetHistoryAsync(id, cancellationToken);
    return history is null
        ? Results.NotFound(new ApiError("TICKET_NOT_FOUND", $"Không tìm thấy ticket {id}."))
        : Results.Ok(history);
});

app.MapPatch("/tickets/{id:guid}/status", async (
    Guid id,
    ChangeStatusRequest request,
    TicketRepository repository,
    CancellationToken cancellationToken) =>
{
    if (!Enum.IsDefined(request.Status))
        return Results.BadRequest(new ApiError("INVALID_STATUS", "Status không hợp lệ."));
    if (request.ExpectedVersion < 1)
        return Results.BadRequest(new ApiError("INVALID_VERSION", "ExpectedVersion phải lớn hơn 0."));
    if (request.Reason?.Length > 1_000)
        return Results.BadRequest(new ApiError("INVALID_REASON", "Reason tối đa 1000 ký tự."));

    var result = await repository.ChangeStatusAsync(id, request, cancellationToken);
    if (result.Ticket is not null) return Results.Ok(result.Ticket);
    if (result.ErrorCode == "TICKET_NOT_FOUND")
        return Results.NotFound(new ApiError(result.ErrorCode, result.ErrorMessage!));
    if (result.ErrorCode == "VERSION_CONFLICT")
        return Results.Conflict(new ApiError(result.ErrorCode, result.ErrorMessage!));
    return Results.UnprocessableEntity(new ApiError(result.ErrorCode!, result.ErrorMessage!));
});

app.Run();

static bool TryParseEnum<TEnum>(string? raw, out TEnum? value) where TEnum : struct, Enum
{
    value = default;
    if (raw is null) return true;
    if (!Enum.TryParse<TEnum>(raw, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed)) return false;
    value = parsed;
    return true;
}
