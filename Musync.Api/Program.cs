using Musync.Api.Contracts.Exceptions;
using Musync.Api.ExceptionHandlers;
using Musync.Api.Middleware;
using Musync.Application;
using Musync.Persistance;
using Musync.Persistance.DatabaseContext;
using Musync.Persistance.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using System.Threading.RateLimiting;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddPersistanceServices(builder.Configuration);
builder.Services.AddApplicationServices(builder.Configuration);

builder.Services.AddHttpContextAccessor();

builder.Services.AddControllers();

// Configure Swagger with JWT bearer support so the injected JS can preauthorize
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "API v1", Version = "v1" });

    c.AddSecurityDefinition("bearerAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Authorization header using the Bearer scheme."
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "bearerAuth" }
            },
            new string[] { }
        }
    });
});

builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Rate limiting - throttles auth endpoints (register/login/refresh) per client IP to slow
// brute-force/credential-stuffing attempts. See AuthController for where "auth" is applied.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

// Exception handlers
builder.Services.AddScoped<IExceptionHandler, BadRequestExceptionHandler>();
builder.Services.AddScoped<IExceptionHandler, NotFoundExceptionHandler>();
builder.Services.AddScoped<IExceptionHandler, ForbiddenExceptionHandler>();
builder.Services.AddScoped<IExceptionHandler, UnauthorizedAccessExceptionHandler>();
builder.Services.AddScoped<IExceptionHandler, DefaultExceptionHandler>();

var app = builder.Build();

// Create or upgrade the SQLite database on startup, so a fresh clone or a fresh Docker
// volume runs with no separate `dotnet ef database update` step. A no-op when up to date.
// With SeedDemoData on (Development, see appsettings.Development.json), an empty database
// is then filled with the demo dataset in SeedData/. A database with any user is left alone.
using (IServiceScope scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<MusyncDbContext>().Database.Migrate();

    if (app.Configuration.GetValue("SeedDemoData", false))
    {
        await DemoDataSeeder.SeedAsync(
            scope.ServiceProvider,
            Path.Combine(AppContext.BaseDirectory, "SeedData"),
            app.Environment.WebRootPath,
            app.Logger);
    }
}

app.UseMiddleware<ExceptionMiddleware>();

app.UseHttpsRedirection();

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "API v1");
        options.RoutePrefix = string.Empty;
        options.InjectStylesheet("swagger-ui/SwaggerDark.css");
        // Inject custom JS that adds the Auto-Login button and performs login
        options.InjectJavascript("swagger-ui/swagger-auth.js");
    });
}

app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

app.MapControllers();

app.Run();
