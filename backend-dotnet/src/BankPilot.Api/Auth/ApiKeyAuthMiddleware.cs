using BankPilot.Auth.Dto;
using BankPilot.Auth.Exceptions;
using BankPilot.Auth.Service;

namespace BankPilot.Auth;

/// <summary>Deny-by-default x-api-key enforcement; only the allow-list below is reachable without a key.</summary>
public class ApiKeyAuthMiddleware(RequestDelegate next)
{
    public const string ApiKeyHeader = "x-api-key";
    public const string AuthenticatedUserKey = "bankpilot.authenticatedUser";

    private static readonly HashSet<string> PublicPostPaths = ["/auth/signup", "/auth/login"];
    private static readonly HashSet<string> PublicExactPaths = ["/swagger-ui.html", "/v3/api-docs"];
    private static readonly string[] PublicPrefixes = ["/swagger-ui/", "/v3/api-docs/"];
    private static readonly string[] UnsafeFragments = ["..", "//", ";", "%", "\\", "/./"];

    public async Task InvokeAsync(HttpContext context)
    {
        if (!ShouldNotFilter(context))
        {
            var authService = context.RequestServices.GetRequiredService<IAuthService>();
            // UnauthorizedException propagates to the exception-handler middleware, which renders the 401 body.
            context.Items[AuthenticatedUserKey] = authService.ResolveApiKey(context.Request.Headers[ApiKeyHeader].FirstOrDefault());
        }

        await next(context);
    }

    private static bool ShouldNotFilter(HttpContext context)
    {
        string path = context.Request.Path.Value ?? "";
        if (PublicPostPaths.Contains(path))
        {
            return HttpMethods.IsPost(context.Request.Method);
        }

        if (PublicExactPaths.Contains(path))
        {
            return true;
        }

        return PublicPrefixes.Any(p => path.StartsWith(p, StringComparison.Ordinal))
            && !HasUnsafeFragment(path)
            && !HasUnsafeFragment(RawPath(context));
    }

    private static bool HasUnsafeFragment(string path) => UnsafeFragments.Any(f => path.Contains(f, StringComparison.Ordinal));

    private static string RawPath(HttpContext context)
    {
        string raw = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget ?? "";
        int q = raw.IndexOf('?');
        return q >= 0 ? raw[..q] : raw;
    }
}

public static class ApiKeyAuthExtensions
{
    public static IApplicationBuilder UseApiKeyAuth(this IApplicationBuilder app) =>
        app.UseMiddleware<ApiKeyAuthMiddleware>();

    public static UserResponse GetAuthenticatedUser(this HttpContext context) =>
        context.Items[ApiKeyAuthMiddleware.AuthenticatedUserKey] as UserResponse ?? throw new UnauthorizedException();
}
