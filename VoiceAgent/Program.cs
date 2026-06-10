using Microsoft.EntityFrameworkCore;
using VoiceAgent.Models;
using VoiceAgent.Services;

var builder = WebApplication.CreateBuilder(args);

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Services
builder.Services.AddSingleton<OpenAIService>();
builder.Services.AddSingleton<TwilioService>();
builder.Services.AddSingleton<VapiService>();
builder.Services.AddSingleton<FeedbackCollectionService>();
builder.Services.AddSingleton<OrderCollectionService>();

// Controllers + Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Auto-create database tables
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

// Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.MapGet("/", () => new { service = "Voice Agent - .NET", status = "running", docs = "/swagger" });
app.MapGet("/health", () => new { status = "healthy" });

app.Run();
