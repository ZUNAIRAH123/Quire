namespace Quire.Web.Configurations;

/// <summary>Adds response headers that tell the browser to refuse several common attacks.</summary>
public class SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    // Content Security Policy: only run scripts and styles from our own site. If an attacker managed
    // to get a <script> into a review, the browser would refuse to run it.
    private const string Policy =
        "default-src 'self'; img-src 'self' data:; object-src 'none'; base-uri 'self'; " +
        "form-action 'self'; frame-ancestors 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        // Visual Studio's Hot Reload talks to the page over a local web socket during development.
        headers.ContentSecurityPolicy = environment.IsDevelopment()
            ? Policy + "; connect-src 'self' ws://localhost:* wss://localhost:* http://localhost:* https://localhost:*"
            : Policy;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";

        return next(context);
    }
}
