using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Reflection;

namespace Module.Infrastructure.Configuration;

public static class RequiredConfiguration
{
    public static OptionsBuilder<T> BindRequired<T>(
        this OptionsBuilder<T> builder, IConfiguration configuration, string sectionName) where T : class
    {
        var section = configuration.GetSection(sectionName);
        builder.Services.AddSingleton<IValidateOptions<T>>(new RequiredKeysValidator<T>(builder.Name, section));
        return builder.Bind(section).ValidateDataAnnotations().ValidateOnStart();
    }

    public static T GetRequired<T>(this IConfiguration configuration, string sectionName) where T : class
    {
        var section = configuration.GetSection(sectionName);
        var missing = MissingKeys<T>(section);
        if (missing.Count > 0)
            throw Missing(missing);
        return section.Get<T>()!;
    }

    public static string GetRequiredValue(this IConfiguration configuration, string key)
    {
        var value = configuration[key];
        return string.IsNullOrWhiteSpace(value) ? throw Missing([key]) : value;
    }

    public static string[] GetRequiredValues(this IConfiguration configuration, string key)
    {
        var values = configuration.GetSection(key).Get<string[]>() ?? [];
        return values.Length > 0 ? values : throw Missing([$"{key}:0"]);
    }

    public static InvalidOperationException Missing(IReadOnlyList<string> keys) => new(Message(keys));

    private static string Message(IReadOnlyList<string> keys) =>
        $"Falta configuración obligatoria: {string.Join(", ", keys)}. " +
        $"Defínela en User Secrets (desarrollo) o como variable de entorno, por ejemplo {ToEnvironmentName(keys[0])}. " +
        "Los valores recomendados están en la sección de configuración del README.";

    private static string ToEnvironmentName(string key) => key.Replace(":", "__").ToUpperInvariant();

    private static List<string> MissingKeys<T>(IConfigurationSection section) =>
        typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true })
            .Where(property => string.IsNullOrWhiteSpace(section[property.Name]))
            .Select(property => $"{section.Path}:{property.Name}")
            .ToList();

    private sealed class RequiredKeysValidator<T>(string? optionsName, IConfigurationSection section)
        : IValidateOptions<T> where T : class
    {
        public ValidateOptionsResult Validate(string? name, T options)
        {
            if (optionsName is not null && name != optionsName)
                return ValidateOptionsResult.Skip;

            var missing = MissingKeys<T>(section);
            return missing.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(Message(missing));
        }
    }
}
