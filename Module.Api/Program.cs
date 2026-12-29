using Module.Api.Auth;
using Module.Api.Authorization;
using Module.Api.Infrastructure;
using Module.Application;
using Module.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddWebApi()
    .AddCorsPolicy(builder.Configuration)
    .AddJwtAuthentication(builder.Configuration)
    .AddPermissionAuthorization()
    .AddRefreshCookie(builder.Configuration)
    .AddTrustedProxies(builder.Configuration)
    .AddRateLimitPolicies();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseJsonErrors();

if (app.Environment.IsDevelopment())
    app.MapApiReference();

await app.SeedDatabaseAsync();

app.UseHttpsRedirection();
app.UseCors(CorsPolicies.Default);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

public partial class Program;
