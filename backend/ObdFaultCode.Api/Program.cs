using Microsoft.EntityFrameworkCore;
using ObdFaultCode.Api.Data;
using ObdFaultCode.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var connectionString = builder.Configuration.GetConnectionString("FaultCodes")
    ?? "Data Source=fault-codes.db";
builder.Services.AddDbContext<ObdDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddScoped<FaultCodeCatalogue>();

var app = builder.Build();

// The seed file is the source of truth: create the SQLite schema if needed
// and sync Data/fault-codes.json into it before serving anything.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ObdDbContext>();
    var count = await FaultCodeSeeder.SyncAsync(db);
    app.Logger.LogInformation("Fault-code catalogue ready: {Count} codes.", count);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/", () => Results.Ok(new
{
    service = "OBD Fault-Code API",
    docs = "/swagger",
    endpoints = new[]
    {
        "GET /api/fault-codes",
        "GET /api/fault-codes/{code}",
        "GET /api/fault-codes/systems",
    },
}));

app.Run();

// Exposed so the integration tests can boot the real app with
// WebApplicationFactory<Program>.
public partial class Program;
