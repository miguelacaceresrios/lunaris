using System.Text.Json.Serialization;
using Lunaris.Api.Common;
using Lunaris.Api.Features.Admin;
using Lunaris.Api.Features.Auth;
using Lunaris.Api.Features.Cart;
using Lunaris.Api.Features.Catalog;
using Lunaris.Api.Features.Checkout;
using Lunaris.Api.Features.Orders;
using Lunaris.Api.Features.Payments;
using Lunaris.Infrastructure;
using Lunaris.Infrastructure.Inventory;
using Microsoft.AspNetCore.ResponseCompression;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(k => k.AddServerHeader = false);

builder.Services.AddLunarisInfrastructure(sp =>
    sp.GetRequiredService<IConfiguration>().GetConnectionString("Lunaris")
    ?? throw new InvalidOperationException("Missing connection string 'Lunaris'."));
builder.Services.AddOptions<InventoryOptions>().BindConfiguration("Inventory");
builder.Services.AddOptions<WompiOptions>().BindConfiguration("Wompi");

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase));
});
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExceptionHandler>();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecurityTransformer>());

builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
});

builder.Services.AddLunarisAuth();
builder.Services.AddLunarisRateLimiting();
builder.Services.AddLunarisCors();

builder.Services.AddScoped<CartPricer>();
builder.Services.AddScoped<CheckoutService>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseSecurityHeaders();
app.UseResponseCompression();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(o => o.WithTitle("Lunaris API"));
}

var api = app.MapGroup("/api");
api.MapAuthEndpoints();
api.MapCatalogEndpoints();
api.MapCartEndpoints();
api.MapCheckoutEndpoints();
api.MapOrderEndpoints();
api.MapPaymentEndpoints();
api.MapAdminEndpoints();

if (AdminCommand.Matches(args))
{
    return await AdminCommand.RunAsync(app.Services, args);
}

await app.PrepareDatabaseAsync();
await app.RunAsync();
return 0;

public partial class Program;
