using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using StrDss.Api.Authentication;
using StrDss.Data;
using StrDss.Model;
using StrDss.Service;
using StrDss.Service.HttpClients;
using StrDss.Data.Entities;
using Microsoft.EntityFrameworkCore;
using StrDss.Api.Middlewares;
using StrDss.Api;
using StrDss.Service.Bceid;
using Npgsql;
using Serilog;
using OpenTelemetry.Metrics;
using StrDss.Common;
using StrDss.Data.Telemetry;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.WebHost.ConfigureKestrel((context, options) =>
{
    options.AddServerHeader = false;
    options.Limits.MaxResponseBufferSize = 100 * 1024 * 1024;
});

var connectionStringProvider = new ConnectionStringProvider(builder.Configuration);
builder.Services.AddSingleton(connectionStringProvider);

var connectionString = connectionStringProvider.GetConnectionString(b => b.CommandTimeout = 180);

builder.Services.AddHttpContextAccessor();

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container.
builder.Services.AddControllers();

builder.Services.AddDbContext<DssDbContext>(opt =>
{
    opt.UseNpgsql(connectionString, opt => opt.UseNetTopologySuite());

    if (builder.Environment.IsDevelopment())
    {
        opt.EnableDetailedErrors();
        opt.EnableSensitiveDataLogging();
    }
});

//https://github.com/npgsql/efcore.pg/issues/2736#issuecomment-1875391344
NpgsqlConnection.GlobalTypeMapper.UseNetTopologySuite();

builder.Services.AddApiVersioning(options =>
{
    options.ReportApiVersions = true;
    // Clients (frontend, APS) do not send the "version" header, so the default version must be assumed.
#pragma warning disable AV0016
    options.AssumeDefaultVersionWhenUnspecified = true;
#pragma warning restore AV0016
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.ApiVersionReader = new HeaderApiVersionReader("version");
    options.ApiVersionSelector = new CurrentImplementationApiVersionSelector(options);
})
.AddMvc()
.AddApiExplorer();

//Services (registrations generated at compile time by ServiceScan.SourceGenerator)
builder.Services.AddStrDssServices();

//Repository (registrations generated at compile time by ServiceScan.SourceGenerator)
builder.Services.AddStrDssRepositories();

builder.Services.DecorateRepositoriesWithMetrics();

builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddRepositoryMetrics()
        // Built-in .NET runtime metrics (GC, JIT, thread pool, exceptions, etc.)
        .AddRuntimeInstrumentation()
        // Built-in ASP.NET Core server metrics (request duration, active requests, etc.)
        .AddAspNetCoreInstrumentation()
        // Built-in HttpClient metrics (outbound request duration, active requests, etc.)
        .AddHttpClientInstrumentation()
        // Built-in EF Core and Npgsql meters
        .AddMeter("Microsoft.EntityFrameworkCore")
        .AddMeter("Npgsql")
        .AddPrometheusExporter());

//Unit of Work
builder.Services.AddStrDssUnitOfWork();

//Headers
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

//FieldValidationService as Singleton
builder.Services.AddStrDssFieldValidator();

builder.Services.AddHttpClients(builder.Configuration);
builder.Services.AddBceidSoapClient(builder.Configuration);

builder.Services.AddMemoryCache();

builder.Services.AddScoped<KcJwtBearerEvents>();
builder.Services.AddScoped<ApsJwtBearerEvents>();

var apsAuthScheme = "aps";

// Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration.GetValue<string>("SSO_AUTHORITY");
        options.Audience = builder.Configuration.GetValue<string>("SSO_CLIENT");
        options.IncludeErrorDetails = true;
        options.EventsType = typeof(KcJwtBearerEvents);
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            ValidateAudience = true,
            ValidAlgorithms = ["RS256"],
        };
    })
    .AddJwtBearer(apsAuthScheme, options =>
    {
        options.Authority = builder.Configuration.GetValue<string>("APS_AUTHORITY");
        options.IncludeErrorDetails = true;
        options.EventsType = typeof(ApsJwtBearerEvents);
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidAlgorithms = ["RS256"],
        };
    })
;

builder.Services.AddAuthorization(options =>
{
    var defaultAuthorizationPolicyBuilder = new AuthorizationPolicyBuilder(
        JwtBearerDefaults.AuthenticationScheme, apsAuthScheme);
    defaultAuthorizationPolicyBuilder =
        defaultAuthorizationPolicyBuilder.RequireAuthenticatedUser();
    options.DefaultPolicy = defaultAuthorizationPolicyBuilder.Build();
});

builder.Services.AddOpenApi(ApiTags.Default, options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
    options.ShouldInclude = description => description.GroupName != ApiTags.Aps;
    options.AddDocumentTransformer(new ApiOpenApiDocumentTransformer("StrData"));
});

builder.Services.AddOpenApi(ApiTags.Aps, options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
    options.ShouldInclude = description => description.GroupName == ApiTags.Aps;
    options.AddDocumentTransformer(new ApiOpenApiDocumentTransformer($"StrData {ApiTags.Aps}"));
});

builder.Services.AddEndpointsApiExplorer();

var healthCheck = new HealthCheck(connectionString);
builder.Services.AddHealthChecks().AddCheck("DbConnection", healthCheck);

var app = builder.Build();

app.UseResponseCompression();
app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi("/api/swagger/{documentName}/swagger.json");
    app.MapScalarApiReference(options => options
        .WithNonce()
        //.HideDeveloperTools()
        .DisableAgent()
        .WithOpenApiRoutePattern("/api/swagger/{documentName}/swagger.json")
        .AddDocument(ApiTags.Default, "StrData", isDefault: true)
        .AddDocument(ApiTags.Aps, $"StrData {ApiTags.Aps}"));

    // Anonymous diagnostic endpoints (geocoder / jurisdiction lookup) - development only
    app.MapDevelopmentEndpoints();
}

app.UseHealthChecks("/healthz");

app.UseOpenTelemetryPrometheusScrapingEndpoint();

app.UseSecurityHeaders();

app.UseMiddleware<ExceptionMiddleware>();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
