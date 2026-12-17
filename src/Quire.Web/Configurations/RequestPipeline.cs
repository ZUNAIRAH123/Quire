using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.Services;

namespace Quire.Web.Configurations;

public static class RequestPipeline
{
    /// <summary>
    /// Every request passes through these steps from top to bottom, and the response travels back up.
    /// </summary>
    public static void UseStorePipeline(this WebApplication app)
    {
        var requireHttps = app.Services.GetRequiredService<IOptions<SecurityOptions>>().Value.RequireHttps;

        // 1. Errors first, so that a failure in any later step is caught. Customers never see a stack trace.
        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseExceptionHandler("/Home/Error");
            if (requireHttps)
            {
                app.UseHsts();
            }
        }

        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");

        // Azure and Docker call these over plain HTTP, so they sit before the HTTPS redirect.
        app.UseHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.UseHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

        if (requireHttps)
        {
            app.UseHttpsRedirection();
        }

        // 2. Files: CSS, JavaScript and sample images from wwwroot, then uploaded product images.
        app.UseStaticFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(ProductImageStorage.ResolveRoot(
                app.Services.GetRequiredService<IOptions<UploadOptions>>().Value, app.Environment)),
            RequestPath = ProductImageStorage.RequestPath
        });

        // 3. A fixed culture, so "12.50" means the same on every server and in every browser.
        app.UseRequestLocalization(options =>
        {
            options.SetDefaultCulture("en-US").AddSupportedCultures("en-US").AddSupportedUICultures("en-US");
            options.RequestCultureProviders.Clear();
        });

        // 4. Choose the controller, then limit, then identify the user, then check what they may do.
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllerRoute("admin", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
    }
}
