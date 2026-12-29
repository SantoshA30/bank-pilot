using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BankPilot.Config;

public static class OpenApiConfig
{
    public const string ApiKeyScheme = "ApiKeyAuth";

    private static readonly HashSet<string> PublicOperations = ["auth/signup", "auth/login"];

    public static IServiceCollection AddOpenApiDocs(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Loan360 AI - Auth API",
                Version = "1.0.0",
                Description = "Issues the API key required by every other Loan360 AI API (x-api-key header).",
            });
            c.AddSecurityDefinition(ApiKeyScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = "x-api-key",
                Description = "API key issued by POST /auth/signup or POST /auth/login.",
            });
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = ApiKeyScheme },
                }] = Array.Empty<string>(),
            });
            c.OperationFilter<PublicOperationFilter>();
        });
        return services;
    }

    public static IApplicationBuilder UseOpenApiDocs(this IApplicationBuilder app)
    {
        app.UseSwagger(c =>
        {
            c.RouteTemplate = "v3/api-docs/{documentName}";
            c.PreSerializeFilters.Add((doc, _) => doc.Servers = [new OpenApiServer { Url = "/api/v1", Description = "Local demo server" }]);
        });
        app.UseSwaggerUI(c =>
        {
            c.RoutePrefix = "swagger-ui";
            c.SwaggerEndpoint("/api/v1/v3/api-docs/v1", "Loan360 AI");
        });
        app.Use(async (context, next) =>
        {
            if (context.Request.Path == "/swagger-ui.html")
            {
                context.Response.Redirect(context.Request.PathBase + "/swagger-ui/index.html");
                return;
            }
            await next();
        });
        return app;
    }

    private sealed class PublicOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var path = context.ApiDescription.RelativePath?.Trim('/');
            if (path is not null && PublicOperations.Contains(path))
            {
                operation.Security = [];
            }
        }
    }
}
