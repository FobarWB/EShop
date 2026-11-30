using EShop.Catalog.Data;
using EShop.Messaging;
using EShop.Persistence;
using EShop.ProductApi;
using EShop.ProductApi.Repositories;
using EShop.ProductApi.Reservations;
using EShop.ServiceDefaults;
using Microsoft.AspNetCore.HttpLogging;
using Scalar.AspNetCore;

const string ClientCorsPolicy = "Client";

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy(
        ClientCorsPolicy,
        policy =>
            policy
                .WithOrigins(allowedOrigins)
                .WithMethods("GET", "POST", "PUT", "DELETE")
                .AllowAnyHeader()
    )
);

builder.Services.AddServiceDbContext<CatalogDbContext>(builder.Configuration);

// Product changes write events to the outbox (#75); the publisher sends them to RabbitMQ. It is the only publisher
// of the catalog database: events of CategoryApi, if it ever writes some, would go through it too (#85).
builder.Services.AddEShopMessaging(builder.Configuration);
builder.Services.AddOutboxPublisher<CatalogDbContext>();

// The stock of placed orders (#76): reserved on order.placed, returned on order.cancelled.
builder.Services.AddMessageConsumer<OrderEventsHandler, CatalogDbContext>(
    OrderEventsQueue.Definition
);
builder.Services.AddHealthChecks().AddDbContextCheck<CatalogDbContext>();
builder.Services.AddEShopAuthentication(builder.Configuration);
builder.Services.AddEShopProblemDetails();

builder.Services.AddControllers();

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(
        (document, _, _) =>
        {
            document.Info.Title = "EShop Product API";
            document.Info.Version = "v1";
            return Task.CompletedTask;
        }
    );
});

builder.Services.AddHttpLogging(options =>
{
    // Metadata only: request and response bodies may contain passwords and tokens.
    options.LoggingFields =
        HttpLoggingFields.RequestPropertiesAndHeaders
        | HttpLoggingFields.ResponsePropertiesAndHeaders
        | HttpLoggingFields.Duration;
});

builder.Services.AddScoped<IProductRepository, ProductRepository>();

var app = builder.Build();

// First in the pipeline: catches exceptions thrown by everything after it.
app.UseExceptionHandler();

app.UseHttpLogging();

app.UseCors(ClientCorsPolicy);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous(); // OpenAPI document: /openapi/v1.json
    app.MapScalarApiReference().AllowAnonymous(); // interactive UI: /scalar
}

app.UseAuthentication();
app.UseAuthorization();

app.UseMiddleware<SecurityHeaders>();

app.MapControllers();

// Liveness and database connectivity for Docker and the proxy; health probes are not worth an HTTP log entry.
app.MapHealthChecks("/health").AllowAnonymous().WithHttpLogging(HttpLoggingFields.None);

app.Run();
