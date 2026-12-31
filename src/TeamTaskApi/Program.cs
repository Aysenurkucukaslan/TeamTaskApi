using System.Diagnostics;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using TeamTaskApi.Data;
using TeamTaskApi.Dtos;
using TeamTaskApi.Middleware;
using TeamTaskApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<ICurrentUserAccessor, CurrentUserAccessor>();
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<ReportService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // DataAnnotations / model binding hatalarının da aynı ErrorResponse formatında dönmesini sağlar.
        options.InvalidModelStateResponseFactory = context =>
        {
            var messages = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Geçersiz alan değeri." : e.ErrorMessage)
                .Distinct()
                .ToList();

            var error = new ErrorResponse(
                "validation_error",
                string.Join(" ", messages),
                StatusCodes.Status400BadRequest,
                DateTime.UtcNow);

            return new BadRequestObjectResult(error);
        };
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Team Task API",
        Version = "v1",
        Description = "Intellium Backend Staj Vaka Çalışması - Ekip Görev Takip API'si. Tüm /api/* isteklerinde X-User-Id başlığı (1: Ayşe [Yönetici], 2: Mehmet, 3: Zeynep, 4: Can) zorunludur."
    });

    options.AddSecurityDefinition(CurrentUserMiddleware.HeaderName, new OpenApiSecurityScheme
    {
        Name = CurrentUserMiddleware.HeaderName,
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "İsteği yapan kullanıcının ID'si (1=Ayşe, 2=Mehmet, 3=Zeynep, 4=Can)."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = CurrentUserMiddleware.HeaderName
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Uygulama açılışında migration'ları uygula ve 4 başlangıç kullanıcısını ekle.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await SeedData.EnsureDefaultUsersAsync(db);

    var bulkArg = args.FirstOrDefault(a => a.StartsWith("--seed-bulk", StringComparison.OrdinalIgnoreCase));
    if (bulkArg is not null)
    {
        var count = 10_000;
        if (bulkArg.Contains('=') && int.TryParse(bulkArg.Split('=')[1], out var parsed) && parsed > 0)
        {
            count = parsed;
        }

        Console.WriteLine($"{count} adet örnek görev oluşturuluyor...");
        var stopwatch = Stopwatch.StartNew();
        var inserted = await SeedData.SeedBulkTasksAsync(db, count);
        stopwatch.Stop();
        Console.WriteLine($"{inserted} görev ve durum geçmişi {stopwatch.Elapsed.TotalSeconds:F2} saniyede eklendi.");
        return;
    }
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI();

app.UseMiddleware<CurrentUserMiddleware>();

app.MapControllers();

app.Run();
