using ObdFaultCode.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<FaultCodeCatalogue>();

var app = builder.Build();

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
