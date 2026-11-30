using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

namespace RaizesDoNordeste.Api.Hosting;

public static class OpenApiSetup
{
    private const string SchemeName = "Bearer";
    private const string ProblemMediaType = "application/problem+json";

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Raizes do Nordeste API",
                    Version = "v1",
                    Description = "Back-end of the Raizes do Nordeste restaurant network: multichannel orders, per-unit menus and stock, external payments, loyalty with LGPD consent and headquarters reports. Errors follow RFC 9457 (application/problem+json) with errorCode, traceId, correlationId and timestamp."
                };
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Access token returned by POST /api/v1/auth/login."
                };
                return Task.CompletedTask;
            });
            options.AddOperationTransformer(DescribeCommonResponsesAsync);
        });
        return services;
    }

    private static async Task DescribeCommonResponsesAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var requiresAuthorization = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
        var rateLimited = !metadata.OfType<DisableRateLimitingAttribute>().Any();
        var schema = await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), null, cancellationToken);
        operation.Responses ??= new OpenApiResponses();

        if (requiresAuthorization)
        {
            AddProblemResponse(operation, schema, StatusCodes.Status401Unauthorized, "The access token is missing, invalid, expired or belongs to an inactive account.");
            AddProblemResponse(operation, schema, StatusCodes.Status403Forbidden, "The authenticated role or unit is not allowed to perform this operation.");
            if (context.Document is not null)
            {
                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = []
                });
            }
        }

        if (operation.Parameters?.Any(parameter => parameter.In == ParameterLocation.Query) == true)
        {
            AddProblemResponse(operation, schema, StatusCodes.Status400BadRequest, "A query parameter is malformed or outside the accepted values.");
        }

        if (rateLimited)
        {
            AddProblemResponse(operation, schema, StatusCodes.Status429TooManyRequests, "The rate limit was exceeded. Retry after the number of seconds in the Retry-After header.");
        }

        AddProblemResponse(operation, schema, StatusCodes.Status503ServiceUnavailable, "A dependency is temporarily unavailable. Retry after the number of seconds in the Retry-After header.");
    }

    private static void AddProblemResponse(OpenApiOperation operation, IOpenApiSchema schema, int status, string description)
    {
        var key = status.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (operation.Responses!.ContainsKey(key))
        {
            return;
        }

        operation.Responses[key] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                [ProblemMediaType] = new() { Schema = schema }
            }
        };
    }
}
