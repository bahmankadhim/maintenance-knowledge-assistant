using System.Text;
using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Mka.Api.Auth;
using Mka.Api.Data;
using Mka.Api.Infrastructure;
using Mka.Api.Repositories;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using Azure.Search.Documents.Indexes;
using Mka.Rag;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));


builder.Services.AddScoped<IEquipmentRepository, EfEquipmentRepository>();
builder.Services.AddScoped<IWorkOrderRepository, EfWorkOrderRepository>();

// Core Tools (func start) sets AZURE_FUNCTIONS_ENVIRONMENT=Development locally.
// Don't use WEBSITE_INSTANCE_ID: Flex Consumption does not set it.
var isLocal = Environment.GetEnvironmentVariable("AZURE_FUNCTIONS_ENVIRONMENT") == "Development";
TokenCredential credential = isLocal
    ? new AzureCliCredential()
    : new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned);

builder.Services.AddSingleton(_ =>
{
    var storage = builder.Configuration.GetSection("Storage");
    var service = new BlobServiceClient(new Uri(storage["BlobEndpoint"]!), credential);
    return service.GetBlobContainerClient(storage["Container"]);
});

// One AzureOpenAIClient, shared by the chat and embedding clients (same endpoint, same credential).
builder.Services.AddSingleton(_ =>
    new AzureOpenAIClient(new Uri(builder.Configuration["AzureOpenAI:Endpoint"]!), credential)); // no key

builder.Services.AddSingleton(sp => sp.GetRequiredService<AzureOpenAIClient>()
    .GetChatClient(builder.Configuration["AzureOpenAI:ChatDeployment"])); // deployment name, not model name

builder.Services.AddSingleton(sp => sp.GetRequiredService<AzureOpenAIClient>()
    .GetEmbeddingClient(builder.Configuration["AzureOpenAI:EmbeddingDeployment"]));

builder.Services.AddSingleton(_ =>
{
    var search = builder.Configuration.GetSection("Search");
    var indexClient = new SearchIndexClient(new Uri(search["Endpoint"]!), credential); // no key
    return new KnowledgeIndex(indexClient, search["IndexName"]!);
});

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sql => sql.EnableRetryOnFailure(
        maxRetryCount: 6,
        maxRetryDelay: TimeSpan.FromSeconds(30),
        errorNumbersToAdd: null)));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var jwt = builder.Configuration.GetSection("Jwt");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwt["Issuer"],
        ValidateAudience = true,
        ValidAudience = jwt["Audience"],
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1)
    };
});

builder.Services.AddAuthorization();
builder.Services.AddSingleton<TokenService>();

var app = builder.Build();

// Apply pending EF Core migrations at startup (enabled only where configured, e.g. Azure dev)
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }