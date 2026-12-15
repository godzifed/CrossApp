using Contracts;
using Api.Endpoints;
using Api.Infrastructure;
using Api.Validation;
using Core.Abstractions;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

builder.Services.AddDbContext<AppDbContext>((sp, o) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var env = sp.GetRequiredService<IHostEnvironment>();

    var raw = config.GetConnectionString("AppDb") ?? "Data Source=data/app.db";
    var csb = new SqliteConnectionStringBuilder(raw);
    if (!string.Equals(csb.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
    {
        var fullPath = Path.IsPathRooted(csb.DataSource)
            ? csb.DataSource
            : Path.Combine(env.ContentRootPath, csb.DataSource);

        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        csb.DataSource = fullPath;
    }

    o.UseSqlite(csb.ConnectionString);
});

builder.Services.AddScoped<ICatalogStore, EfCatalogStore>();
builder.Services.AddSingleton<IValidator<SaveProductRequest>, SaveProductRequestValidator>();

var webOrigin = builder.Configuration["Cors:WebOrigin"] ?? "http://localhost:5090";
builder.Services.AddCors(o => o.AddPolicy("web", p =>
    p.WithOrigins(webOrigin)
     .AllowAnyHeader()
     .AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();

    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors("web");
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapProducts();

app.Run();

