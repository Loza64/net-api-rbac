using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Module.Api.Infrastructure;

public static class FieldErrors
{
    private static readonly Regex FrameworkMessage = new(
        "^(The JSON value|The .* field is required|'.*' is invalid|The value)", RegexOptions.Compiled);

    public static string ToFieldName(string propertyName)
    {
        var name = propertyName.TrimStart('$', '.');
        return string.Join('.', name.Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => char.ToLowerInvariant(segment[0]) + segment[1..]));
    }

    public static BadRequestObjectResult BadRequest(IReadOnlyDictionary<string, string[]> errors)
    {
        var message = new Dictionary<string, object>();
        foreach (var (field, messages) in errors)
            message[field] = messages.Length == 1 ? messages[0] : messages;

        return new BadRequestObjectResult(new ExceptionResponse(StatusCodes.Status400BadRequest, message));
    }

    public static BadRequestObjectResult FromModelState(ModelStateDictionary modelState)
    {
        var errors = modelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .GroupBy(entry => string.IsNullOrEmpty(entry.Key) ? "body" : ToFieldName(entry.Key))
            .ToDictionary(
                group => group.Key,
                group => group.SelectMany(entry => entry.Value!.Errors)
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Valor inválido."
                        : FrameworkMessage.IsMatch(error.ErrorMessage) ? "Valor inválido." : error.ErrorMessage)
                    .Distinct()
                    .ToArray());

        return BadRequest(errors);
    }
}
