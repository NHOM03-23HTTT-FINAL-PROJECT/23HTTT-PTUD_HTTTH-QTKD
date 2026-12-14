using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using QTKD.Api.Filters;

namespace QTKD.Api.Authentication;

internal static class PaymentsOpenApi
{
    public static void AddPaymentsOpenApi(this IServiceCollection services) => services.AddOpenApi("payments", options =>
    {
        options.ShouldInclude = api => api.RelativePath?.StartsWith("api/v1/payments", StringComparison.Ordinal) == true;
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "QTKD Payments API";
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

            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", Response("Authentication required."));
            operation.Responses.TryAdd("403", Response(write || path.EndsWith("/submit-preview", StringComparison.Ordinal)
                ? "FORBIDDEN, NOT_STATEMENT_CREATOR, NOT_ASSIGNEE, NOT_RESPONSIBLE_ACCOUNTANT or CSRF_REJECTED."
                : "FORBIDDEN."));
            if (api.ParameterDescriptions.Any(parameter => parameter.Source == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Path))
                operation.Responses.TryAdd("404", Response("NOT_FOUND."));
            if (path.EndsWith("/submit", StringComparison.Ordinal))
            {
                operation.Responses.TryAdd("400", Response("IDEMPOTENCY_KEY_REQUIRED."));
                operation.Responses.TryAdd("409", Response("PAYMENT_REJECTED_FINAL, PAYMENT_ALREADY_SUBMITTED, PAYMENT_INVALID_STATUS, VERSION_MISMATCH, ROUTE_CHANGED, CHANGE_REQUEST_PENDING, PERIOD_UNLOCKED, PAYMENT_SOURCE_CHANGED, RECONCILIATION_INCOMPLETE, NO_ACCOUNTING_MANAGER, NO_ACCOUNTING_REVIEWER or NO_BOARD_APPROVER."));
                operation.Responses.TryAdd("422", Response("VALIDATION."));
            }
            else if (path.EndsWith("/decisions", StringComparison.Ordinal))
            {
                operation.Responses.TryAdd("400", Response("IDEMPOTENCY_KEY_REQUIRED."));
                operation.Responses.TryAdd("409", Response("PAYMENT_NOT_SUBMITTED, STEP_ALREADY_PROCESSED, STEP_OUT_OF_ORDER, VERSION_MISMATCH, CHANGE_REQUEST_PENDING, PERIOD_UNLOCKED, PAYMENT_SOURCE_CHANGED, RECONCILIATION_INVALID, INVALID_WORKFLOW_SNAPSHOT or NO_BOARD_APPROVER."));
                operation.Responses.TryAdd("422", Response("COMMENT_REQUIRED, REVISION_DETAIL_REQUIRED or VALIDATION."));
            }
            else if (path.EndsWith("/issue", StringComparison.Ordinal) || path.EndsWith("/issue-delivery/retry", StringComparison.Ordinal))
            {
                operation.Responses.TryAdd("400", Response("IDEMPOTENCY_KEY_REQUIRED."));
                operation.Responses.TryAdd("409", Response("PAYMENT_ALREADY_ISSUED, PAYMENT_NOT_SIGNED, VERSION_MISMATCH, CHANGE_REQUEST_PENDING, SIGNED_FILE_UNAVAILABLE, SIGNED_FILE_CHANGED, ISSUED_FILE_EVIDENCE_MISSING, SIGNING_EVIDENCE_MISSING, SIGNATURE_INVALID or SIGNED_VERSION_MISMATCH."));
                operation.Responses.TryAdd("422", Response("VALIDATION."));
            }
            else if (path.EndsWith("/signed-file", StringComparison.Ordinal))
            {
                operation.Responses.TryAdd("409", Response("PAYMENT_NOT_SIGNED, SIGNED_FILE_UNAVAILABLE, SIGNED_FILE_CHANGED or ISSUED_FILE_EVIDENCE_MISSING."));
            }
            else if (write)
            {
                operation.Responses.TryAdd("409", Response("Conflicting payment state or source change."));
            }
            return Task.CompletedTask;
        });
    });

    private static OpenApiResponse Response(string description) => new() { Description = description };
}
