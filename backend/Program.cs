using MedVerityAI.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Register application services
builder.Services.AddSingleton<LlmService>();
builder.Services.AddSingleton<VectorStoreService>();
builder.Services.AddSingleton<DocumentProcessingService>();
builder.Services.AddSingleton<RiskDetectionService>();
builder.Services.AddSingleton<MedVerityOrchestrator>();
builder.Services.AddSingleton<IAdvancedFeaturesService, AdvancedFeaturesService>();

// Configure CORS for frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Use(async (context, next) =>
{
    if (context.Request.Headers.ContainsKey("Access-Control-Request-Private-Network"))
    {
        context.Response.Headers.Append("Access-Control-Allow-Private-Network", "true");
    }
    if (HttpMethods.IsOptions(context.Request.Method))
    {
        context.Response.Headers.Append("Access-Control-Allow-Origin", "*");
        context.Response.Headers.Append("Access-Control-Allow-Methods", "GET, POST, PUT, DELETE, OPTIONS");
        context.Response.Headers.Append("Access-Control-Allow-Headers", "*");
        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return;
    }
    await next();
});

app.UseCors("AllowFrontend");

// Serve static files from wwwroot for the frontend
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

// Fallback to index.html for SPA routing
app.MapFallbackToFile("index.html");

Console.WriteLine(@"
╔══════════════════════════════════════════════════════════════╗
║                                                              ║
║     🏥  MedVerity AI - Medical Document Intelligence  🏥     ║
║                                                              ║
║     Backend API:  http://localhost:5000/swagger               ║
║     Frontend UI:  http://localhost:5000                       ║
║     Health Check: http://localhost:5000/api/medverity/health  ║
║                                                              ║
╚══════════════════════════════════════════════════════════════╝
");

app.Run();
