using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using Azure.Search.Documents.Indexes;
using Mka.Rag;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);
var config = builder.Configuration;

// Core Tools (func start) sets AZURE_FUNCTIONS_ENVIRONMENT=Development locally.
// Don't use WEBSITE_INSTANCE_ID: Flex Consumption does not set it.
var isLocal = Environment.GetEnvironmentVariable("AZURE_FUNCTIONS_ENVIRONMENT") == "Development";
TokenCredential credential = isLocal
    ? new AzureCliCredential()
    : new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned);

builder.Services.AddSingleton(_ =>
    new AzureOpenAIClient(new Uri(config["AzureOpenAI:Endpoint"]!), credential)
        .GetEmbeddingClient(config["AzureOpenAI:EmbeddingDeployment"]));

builder.Services.AddSingleton(_ =>
    new KnowledgeIndex(
        new SearchIndexClient(new Uri(config["Search:Endpoint"]!), credential),
        config["Search:IndexName"]!));

builder.Build().Run();