using AlloggiatiService;

using BookingCalendarApi;
using BookingCalendarApi.Clients;
using BookingCalendarApi.Filters;
using BookingCalendarApi.Models.Configurations;
using BookingCalendarApi.Repository;
using BookingCalendarApi.Repository.Common;
using BookingCalendarApi.Repository.NETCore;
using BookingCalendarApi.Services;

using C59Service;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using Serilog;

using System.Text;

var builder = WebApplication.CreateBuilder(args);

// on AWS the secrets (DB:ConnectionString and JWT:Key) come from the Parameter Store, locally from user secrets
var parameterPath = builder.Configuration["SSM_PARAMETER_PATH"];
if (!string.IsNullOrEmpty(parameterPath))
{
    builder.Configuration.AddSystemsManager(config =>
    {
        config.Path = parameterPath;
        config.ReloadAfter = TimeSpan.FromMinutes(5);
        config.Optional = false;
    });
}

Log.Logger = new LoggerConfiguration().ReadFrom.Configuration(builder.Configuration).CreateLogger();

builder.Services.AddOptions();
builder.Services.Configure<JWT>(builder.Configuration.GetSection("JWT"));
builder.Services.Configure<ApiSettings>(builder.Configuration.GetSection("ApiSettings"));

builder.Services.AddAWSLambdaHosting(LambdaEventSource.RestApi);

builder.Services.AddSerilog();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    var key = Encoding.UTF8.GetBytes(builder.Configuration["JWT:Key"]!);
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = false,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["JWT:Issuer"],
        IssuerSigningKey = new SymmetricSecurityKey(key),
    };
    options.Events = new JwtBearerEvents
    {
        OnAuthenticationFailed = context =>
        {
            if (context.Exception.GetType() == typeof(SecurityTokenExpiredException))
            {
                context.Response.Headers.Append("IS-TOKEN-EXPIRED", "true");
            }
            return Task.CompletedTask;
        },
    };
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        name: "CorsPolicy",
        policy =>
        {
            policy
                .WithOrigins(builder.Configuration["FrontendUrl"]!)
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
});

builder.Services
    .AddControllers(options =>
    {
        options.Filters.Add<ExceptionFilter>();
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<BookingCalendarContext>((options) =>
    options.UseMySql(
        builder.Configuration.GetSection("DB:ConnectionString").Value,
        new MySqlServerVersion(new Version(8, 0, 29))
    )
);

// runs the queries of the services with EF Core
QueryWrapperFactory.Current = new EFCore6QueryWrapperFactory();

// scoped services
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUserClaimsProvider, UserClaimsProvider>();
builder.Services.AddHttpClient<IIperbooking, Iperbooking>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Iperbooking:BaseUrl"] ?? Iperbooking.DEFAULT_BASE_URL);
}).RemoveAllLoggers(); // its urls contain the credentials
builder.Services.AddScoped<IAlloggiatiServiceSession, AlloggiatiServiceSession>();
builder.Services.AddScoped<DataContext>();
builder.Services.AddScoped<IStructureService, StructureService>();

// transient services
builder.Services.AddTransient<IRepository, Repository>();
builder.Services.AddTransient<IAuthService, AuthService>();
builder.Services.AddTransient<IUserService, UserService>();
builder.Services.AddTransient<IBookingsService, BookingsService>();
builder.Services.AddTransient<IAssignmentsService, AssignmentsService>();
builder.Services.AddTransient<ICityTaxService, CityTaxService>();
builder.Services.AddTransient<IClientsService, ClientsService>();
builder.Services.AddTransient<IFloorsService, FloorsService>();
builder.Services.AddTransient<IIstatService, IstatService>();
builder.Services.AddTransient<IPoliceService, PoliceService>();
builder.Services.AddTransient<IRoomsService, RoomsService>();
builder.Services.AddTransient<IAssignedBookingComposer, AssignedBookingComposer>();
builder.Services.AddTransient<IPoliceClient, PoliceClient>();
builder.Services.AddTransient<IServiceSoap, ServiceSoapClient>();
builder.Services.AddTransient<IAssignedBookingWithGuestsProvider, AssignedBookingWithGuestsProvider>();
builder.Services.AddTransient<EC59ServiceEndpoint, EC59ServiceEndpointClient>();
builder.Services.AddTransient<IC59Client, C59Client>();
builder.Services.AddTransient<IPlaceConverter, PlaceConverter>();
builder.Services.AddTransient<INationConverter, NationConverter>();
builder.Services.AddTransient<ITrackedRecordsComposer, TrackedRecordsComposer>();

builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration.WriteTo.Console();
});

var app = builder.Build();

RequiredSettings.Validate(app.Configuration);

app.UseSerilogRequestLogging();

app.UseCors("CorsPolicy");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// public: tells which version runs and whether it reaches the database, never why it does not
app.MapGet("/health", async (BookingCalendarContext context, IConfiguration configuration, CancellationToken cancellationToken) =>
{
    var database = await context.Database.CanConnectAsync(cancellationToken);
    return Results.Json(
        new { commit = configuration["APP_COMMIT_SHA"] ?? "unknown", database = database ? "ok" : "fail" },
        statusCode: database ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
}).ExcludeFromDescription();

app.Run();

// exposes the entry point to WebApplicationFactory in the integration tests
public partial class Program { }
