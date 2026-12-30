using Module.Api.Auth;
using Module.Application.Abstractions;
using Module.Infrastructure.Persistence.Seeding;
using Scalar.AspNetCore;

namespace Module.Api.Infrastructure;

public static class WebApiExtensions
{
    public static IServiceCollection AddWebApi(this IServiceCollection services)
    {
        services.AddControllers(options =>
            {
                options.Filters.Add<ValidationFilter>();
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()))
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context => FieldErrors.FromModelState(context.ModelState);
                options.SuppressMapClientErrors = true;
            });

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddOpenApi();
        services.AddHealthChecks();
        return services;
    }

    public static WebApplication UseJsonErrors(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages(context =>
            ErrorResponseWriter.WriteAsync(context.HttpContext, context.HttpContext.Response.StatusCode));
        return app;
    }

    public static WebApplication MapApiReference(this WebApplication app)
    {
        app.MapOpenApi().AllowAnonymous();
        app.MapScalarApiReference("/scalar-api").AllowAnonymous();
        app.MapGet("/", () => Results.Redirect("/scalar-api")).ExcludeFromDescription().AllowAnonymous();
        return app;
    }

    public static Task SeedDatabaseAsync(this WebApplication app)
    {
        var migrate = app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:MigrateOnStartup");
        return DbSeeder.SeedAsync(app.Services, migrate);
    }
}
