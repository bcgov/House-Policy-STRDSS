using Scalar.AspNetCore;

namespace StrDss.Api;

public static class SecurityHeadersExtensions
{
    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            context.Response.Headers.Append("content-security-policy", "default-src 'self'; style-src 'self'; img-src 'self' data:; frame-ancestors 'self'; object-src 'none'; base-uri 'self'; form-action 'self';");
            context.Response.OnStarting(() =>
            {
                if (context.Items.TryGetValue(ScalarOptions.NonceHttpContextItemKey, out var value) && value is string nonce)
                {
                    context.Response.Headers.ContentSecurityPolicy = $"default-src 'self'; script-src 'self' 'nonce-{nonce}'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'self'; object-src 'none'; base-uri 'self'; form-action 'self';";
                }
                return Task.CompletedTask;
            });
            context.Response.Headers.Append("strict-transport-security", "max-age=15768000; includeSubDomains; preload");
            context.Response.Headers.Append("x-content-type-options", "nosniff");
            context.Response.Headers.Append("x-frame-options", "SAMEORIGIN");
            context.Response.Headers.Append("x-xss-protection", "0");
            context.Response.Headers.Append("permissions-policy", "geolocation=(), midi=(), sync-xhr=(), microphone=(), camera=(), magnetometer=(), gyroscope=(), fullscreen=(self), payment=()");
            context.Response.Headers.Append("referrer-policy", "strict-origin");
            context.Response.Headers.Append("x-dns-prefetch-control", "off");
            context.Response.Headers.Append("cache-control", "no-cache, no-store, must-revalidate");
            context.Response.Headers.Append("pragma", "no-cache");
            context.Response.Headers.Append("expires", "0");
            await next.Invoke();
        });

        return app;
    }
}
