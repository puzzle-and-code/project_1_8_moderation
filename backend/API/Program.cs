
using API.Tilda;
using Application.DependencyInjections;
using Application.Interfaces.Services;
using Application.Services;
using Infrastructure.Authentication;
using Infrastructure.DependencyInjections;
using Infrastructure.Persistence; // Для AppDbContext при авто-миграции
using Infrastructure.Persistence.Filters;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Reflection;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// 1. Подключаем контроллеры (DataAnnotations на DTO будут валидироваться автоматически)
builder.Services.AddControllers();
builder.Services.Configure<TildaOptions>(builder.Configuration.GetSection(TildaOptions.SectionName));
builder.Services.AddHttpClient<TildaMcpClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.Clear();
    client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", TildaMcpClient.UserAgent);
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IClaimService, ClaimService>();
builder.Services.AddApplication();

// 2. Подключаем слои Application и Infrastructure (EF Core + Npgsql + snake_case)
builder.Services.AddInfrastructure(builder.Configuration);

// 3. Настраиваем авторизацию через JWT Bearer
var jwtOptions = builder.Configuration
    .GetSection(JwtOptions.SectionName)
    .Get<JwtOptions>()
    ?? throw new InvalidOperationException("Секция JWT не найдена в конфигурации.");


if (string.IsNullOrWhiteSpace(jwtOptions.SecretKey))
{
    throw new InvalidOperationException("JWT SecretKey не задан в конфигурации.");
}


builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
            ClockSkew = TimeSpan.Zero
        };
    });


builder.Services.AddAuthorization();


// CORS:
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(
            "http://localhost:5173",
            "http://127.0.0.1:5173",
            "http://localhost:3000",
            "http://127.0.0.1:3000")
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});


// 4. Настраиваем Swagger (Swashbuckle) + кнопку Authorize для JWT
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Project API",
        Version = "v1",
        Description = "Backend API на .NET 8"
    });

    // Filter 400 500 Errors
    options.OperationFilter<SwaggerDefaultErrorFilter>();

    // Добавляем кнопку "Authorize" (замочек) в Swagger для ввода JWT-токена
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Введите ваш JWT токен."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// 5. Dev-окружение: включаем Swagger и автоматически применяем миграции БД при старте
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();
    var DateBaseContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DateBaseContext.Database.MigrateAsync();
}

app.UseHttpsRedirection();

app.UseCors();

// Важен порядок: 
// Сначала UseAuthentication (кто ты?),
app.UseAuthentication();

// Затем UseAuthorization (что тебе можно?)
app.UseAuthorization();

app.MapControllers();

await app.RunAsync();