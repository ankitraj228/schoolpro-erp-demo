using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SchoolPro.Api.Auth;
using SchoolPro.Api.Data;
using SchoolPro.Api.Models;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default");
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (builder.Environment.IsDevelopment()) options.UseSqlite(connectionString);
    else options.UseNpgsql(connectionString);
});
builder.Services.AddScoped<TenantContext>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<PasswordSecrets>();
builder.Services.AddHttpClient<AccountEmail>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("password-email", context =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1)
            }));
});

var jwt = builder.Configuration.GetSection("Jwt");
var jwtKey = jwt["Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32 ||
    (!builder.Environment.IsDevelopment() && jwtKey.Contains("change-before", StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("Configure Jwt:Key with a unique secret of at least 32 characters before starting the API.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal!;
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var id = Access.Id(principal);
                var version = int.TryParse(principal.FindFirst("auth_version")?.Value, out var parsed) ? parsed : 0;
                if (!await db.Users.AnyAsync(user => user.Id == id && user.AuthVersion == version && !user.RequiresPasswordSetup,
                    context.HttpContext.RequestAborted))
                    context.Fail("Session expired.");
            }
        };
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwt["Issuer"],
            ValidAudience = jwt["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var tenantDomains = builder.Configuration.GetSection("Cors:AllowedTenantDomains").Get<string[]>() ?? [];
        if (builder.Environment.IsDevelopment()) origins = [.. origins, "http://localhost:5173"];
        if (origins.Length == 0 && tenantDomains.Length == 0)
            throw new InvalidOperationException("Configure Cors:AllowedOrigins or Cors:AllowedTenantDomains with the deployed frontend domain.");
        policy.SetIsOriginAllowed(origin =>
        {
            if (origins.Contains(origin, StringComparer.OrdinalIgnoreCase)) return true;
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
            return tenantDomains.Any(domain =>
            {
                var suffix = $".{domain.Trim().TrimStart('.')}";
                if (!uri.Host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return false;
                var schoolHost = uri.Host[..^suffix.Length];
                return schoolHost.Length > 0 && !schoolHost.Contains('.');
            });
        }).AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var seedDemoData = app.Environment.IsDevelopment();
    if (app.Environment.IsDevelopment())
    {
        db.Database.EnsureCreated();
        SchemaBootstrapper.Apply(db);
    }
    else
    {
        db.Database.Migrate();
    }
    if (seedDemoData)
    {
        DbSeeder.Seed(db);
        DemoDataSeeder.Seed(db);
    }
    var provisioningEmail = builder.Configuration["Provisioning:AdminEmail"]?.Trim().ToLowerInvariant();
    var provisioningPassword = builder.Configuration["Provisioning:AdminPassword"];
    if (provisioningEmail is not null || provisioningPassword is not null)
    {
        if (string.IsNullOrWhiteSpace(provisioningEmail) || !System.Net.Mail.MailAddress.TryCreate(provisioningEmail, out var address) ||
            address.Address != provisioningEmail || provisioningEmail.Length > 160 || provisioningPassword is not { Length: >= 16 })
            throw new InvalidOperationException("Configure a valid Provisioning:AdminEmail and a Provisioning:AdminPassword of at least 16 characters.");

        var existing = db.Users.SingleOrDefault(user => user.Email == provisioningEmail);
        if (existing is { IsPlatformAdmin: false })
            throw new InvalidOperationException("The provisioning admin email already belongs to a school account.");
        if (existing is null)
        {
            db.Users.Add(new User
            {
                FullName = "SchoolPro Engineering",
                Email = provisioningEmail,
                PasswordHash = PasswordHasher.Hash(provisioningPassword),
                Role = UserRole.Admin,
                IsPlatformAdmin = true
            });
            db.SaveChanges();
        }
    }
    AcademicSetupSeeder.Seed(db);
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var tenant = context.RequestServices.GetRequiredService<TenantContext>();
    var schoolClaim = context.User.FindFirst("school_id")?.Value;
    tenant.SchoolId = int.TryParse(schoolClaim, out var schoolId) ? schoolId : null;
    if (tenant.SchoolId is int activeSchoolId &&
        context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>() is not null)
    {
        var db = context.RequestServices.GetRequiredService<AppDbContext>();
        var userId = Access.Id(context.User);
        var currentRole = await db.SchoolMemberships.AsNoTracking()
            .Where(item => item.SchoolId == activeSchoolId && item.UserId == userId && item.School.IsActive)
            .Select(item => (UserRole?)item.Role)
            .SingleOrDefaultAsync(context.RequestAborted);
        if (currentRole is null || currentRole.ToString() != Access.Role(context.User))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { message = "Your school access has changed. Sign in again." });
            return;
        }
    }
    await next();
});
app.UseAuthorization();
app.MapControllers();
app.Run();
