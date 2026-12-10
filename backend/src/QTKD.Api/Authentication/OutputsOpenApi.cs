using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using QTKD.Api.Filters;

namespace QTKD.Api.Authentication;

internal static class OutputsOpenApi
{
    public static void AddOutputsOpenApi(this IServiceCollection services) => services.AddOpenApi("outputs", options =>
    {
        options.ShouldInclude = api => api.RelativePath?.StartsWith("api/v1/outputs", StringComparison.Ordinal) == true;
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "QTKD Outputs API";
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" }
            };
            foreach (var operation in document.Paths.Values.SelectMany(path => path.Operations!.Values))
                operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
            return Task.CompletedTask;
        });
        options.AddOperationTransformer((operation, context, _) =>
        {
            var api = context.Description;
            var path = api.RelativePath ?? "";
            var write = api.ActionDescriptor.EndpointMetadata.OfType<RequireCsrfAttribute>().Any();
            if (write)
            {
                operation.Parameters ??= [];
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "X-QTKD-CSRF", In = ParameterLocation.Header, Required = true,
                    Description = "Enter 1. The request Origin must be allowed by the API.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String, Default = JsonValue.Create("1") }
                });
            }
            if (api.HttpMethod == "POST" && path.EndsWith("/unlock-requests", StringComparison.Ordinal))
                operation.RequestBody = UnlockMultipart();

            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", Response("Authentication required."));
            operation.Responses.TryAdd("403", Response(write ? "FORBIDDEN or CSRF_REJECTED." : "FORBIDDEN."));
            if (api.ParameterDescriptions.Any(parameter => parameter.Source == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Path))
                operation.Responses.TryAdd("404", Response("NOT_FOUND. The resource might be outside the caller's scope."));
            if (path.EndsWith("/unlock-requests", StringComparison.Ordinal))
                operation.Responses.TryAdd("422", Response(api.HttpMethod == "POST" ? "OUTPUT_UNLOCK_FIELDS or invalid evidence." : "OUTPUT_UNLOCK_STATUS. Filter with Pending or omit status."));
            if (path.EndsWith("/decision", StringComparison.Ordinal))
            {
                operation.Responses.TryAdd("409", Response("OUTPUT_UNLOCK_ALREADY_DECIDED, OUTPUT_UNLOCK_STALE or OUTPUT_UNLOCK_BUSY."));
                operation.Responses.TryAdd("422", Response("An explicit boolean approve and a refusal reason or approval note are required. Missing/null approve returns VALIDATION."));
            }
            else if (path.EndsWith("/relock", StringComparison.Ordinal))
                operation.Responses.TryAdd("409", Response("OUTPUT_RELOCK_STALE, OUTPUT_BLOCKED or OUTPUT_UNLOCK_PERIOD."));
            else if (write || path.EndsWith("/unlock-preview", StringComparison.Ordinal) || path.EndsWith("/relock-preview", StringComparison.Ordinal))
                operation.Responses.TryAdd("409", Response("Conflicting scope, changed version or invalid period state."));
            return Task.CompletedTask;
        });
    });

    private static OpenApiResponse Response(string description) => new() { Description = description };

    private static OpenApiRequestBody UnlockMultipart() => new()
    {
        Required = true,
        Description = "Send OutputUnlockForm as JSON in payload. Include evidence as consecutively numbered parts file-0, file-1, etc.",
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["multipart/form-data"] = new()
            {
                Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Required = new HashSet<string> { "payload" },
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["payload"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "JSON OutputUnlockForm including the impactToken returned by unlock-impact." },
                        ["file-0"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary", Description = "Optional first evidence file." }
                    }
                }
            }
        }
    };
}
