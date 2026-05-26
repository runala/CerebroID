using Azure.Identity;
using Cerebroid.Api.Configuration;
using Cerebroid.Api.Data;
using Cerebroid.Api.Endpoints;
using Cerebroid.Api.Middleware;
using Cerebroid.Api.OpenApi;
using Cerebroid.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Graph;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.Configure<GraphOptions>(builder.Configuration.GetSection(GraphOptions.SectionName));
builder.Services.Configure<ScheduleOptions>(builder.Configuration.GetSection(ScheduleOptions.SectionName));
builder.Services.Configure<ApiKeyOptions>(builder.Configuration.GetSection(ApiKeyOptions.SectionName));

var graphSection = builder.Configuration.GetSection(GraphOptions.SectionName);
var tenantId = graphSection["TenantId"] ?? "";
var clientId = graphSection["ClientId"] ?? "";
var clientSecret = graphSection["ClientSecret"] ?? "";

builder.Services.AddSingleton(_ =>
{
    var credential = new ClientSecretCredential(tenantId, clientId, clientSecret);
    return new GraphServiceClient(credential);
});
builder.Services.AddSingleton<AllowedGroupsService>();
builder.Services.AddSingleton<GroupMembershipService>();
builder.Services.AddSingleton<EligibleUsersService>();

var scheduleSection = builder.Configuration.GetSection(ScheduleOptions.SectionName);
var databasePath = scheduleSection["DatabasePath"] ?? "Data/cerebroid.db";
var absoluteDbPath = Path.IsPathRooted(databasePath)
    ? databasePath
    : Path.Combine(builder.Environment.ContentRootPath, databasePath);
var dbDirectory = Path.GetDirectoryName(absoluteDbPath);
if (!string.IsNullOrEmpty(dbDirectory))
    Directory.CreateDirectory(dbDirectory);

builder.Services.AddDbContextFactory<CerebroidDbContext>(options =>
    options.UseSqlite($"Data Source={absoluteDbPath}"));
builder.Services.AddScoped<ScheduledMembershipService>();
builder.Services.AddScoped<ScheduledMembershipBatchService>();
builder.Services.AddHostedService<ScheduledMembershipWorker>();
builder.Services.AddCerebroidSwagger();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<CerebroidDbContext>>();
    await using var db = await dbFactory.CreateDbContextAsync();
    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
    app.UseCerebroidSwagger();

app.UseHttpsRedirection();
app.UseMiddleware<ApiKeyMiddleware>();
app.MapGroupEndpoints();
app.MapUserEndpoints();
app.MapScheduleEndpoints();
app.MapStatsEndpoints();

app.Run();
