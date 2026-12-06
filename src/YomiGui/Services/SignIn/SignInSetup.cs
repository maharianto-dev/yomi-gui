using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.HttpOverrides;
using YomiGui.Components.SignIn;

namespace YomiGui.Services.SignIn;

public static class SignInSession
{
    private const string StampClaim = "yomi:stamp";

    public static ClaimsPrincipal Create(string stamp) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, "owner"), new Claim(StampClaim, stamp)],
        CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>Signed in with the password as it is now.</summary>
    public static bool IsCurrent(ClaimsPrincipal user, SignInStore store) =>
        user.Identity?.IsAuthenticated == true && store.Stamp is { } stamp && user.HasClaim(StampClaim, stamp);

    /// <summary>
    /// Whether an open page may still act. Without a password only pages that never signed in may, which are
    /// the ones opened on this computer; nobody may while a new password is waited for.
    /// </summary>
    public static bool MayContinue(ClaimsPrincipal user, SignInStore store)
    {
        if (store.Required) return IsCurrent(user, store);
        return !store.ResetPending && user.Identity?.IsAuthenticated != true;
    }
}

public static class SignInSetup
{
    public static void AddYomiSignIn(this IServiceCollection services)
    {
        services.AddSingleton<SignInStore>();
        services.AddSingleton(_ => new SignInThrottle(TimeProvider.System));
        services.AddScoped<CircuitHandler, SignInCircuitGuard>();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "yomi-gui.signin";
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromDays(30);
                options.SlidingExpiration = true;
                options.Events.OnValidatePrincipal = async context =>
                {
                    var store = context.HttpContext.RequestServices.GetRequiredService<SignInStore>();
                    if (context.Principal is { } user && SignInSession.IsCurrent(user, store)) return;
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                };
            });
    }

    /// <summary>Must come before every other part of the pipeline that serves anything.</summary>
    public static void UseYomiSignIn(this WebApplication app)
    {
        // A tunnel on this machine ends https itself; knowing that marks the sign-in cookie as https only.
        app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedProto });
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            var store = context.RequestServices.GetRequiredService<SignInStore>();
            var required = store.Required;
            var decision = SignInGate.Decide(context, required, !required && store.ResetPending);
            switch (decision)
            {
                case GateDecision.Allow:
                    await next(context);
                    break;
                case GateDecision.NoPassword:
                    await Page(StatusCodes.Status403Forbidden, noPassword: true).ExecuteAsync(context);
                    break;
                default:
                    if (HttpMethods.IsGet(context.Request.Method) && context.Request.Headers.Accept.ToString().Contains("text/html"))
                    {
                        context.Response.Redirect(decision == GateDecision.ChoosePassword ? "/new-password" : "/login");
                    }
                    else
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await context.Response.WriteAsync("Sign in first.");
                    }

                    break;
            }
        });
    }

    public static void MapYomiSignIn(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/login", (HttpContext context, SignInStore store) =>
            !store.Required || SignInSession.IsCurrent(context.User, store) ? Results.Redirect("/") : Page(StatusCodes.Status200OK));

        routes.MapPost("/login", async (HttpContext context, SignInStore store, SignInThrottle throttle,
            IAntiforgery antiforgery, ILogger<SignInStore> logger) =>
        {
            if (!store.Required || !await antiforgery.IsRequestValidAsync(context)) return Results.Redirect("/login");

            var password = (await context.Request.ReadFormAsync(context.RequestAborted))["password"].ToString();
            var stamp = store.Stamp;
            var client = SignInGate.ClientKey(context);
            var (result, wait) = await throttle.TryAsync(client, () => store.Verify(password), context.RequestAborted);

            if (result == AttemptResult.Accepted && stamp is not null)
            {
                await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, SignInSession.Create(stamp),
                    new AuthenticationProperties { IsPersistent = true });
                return Results.Redirect("/");
            }

            if (result == AttemptResult.Wrong) logger.LogWarning("Wrong password from {Client}.", client);
            var minutes = (int)Math.Ceiling(wait.TotalMinutes);
            return result switch
            {
                AttemptResult.Busy => Page(StatusCodes.Status429TooManyRequests, "Too many attempts at once. Try again in a moment."),
                AttemptResult.Locked => Page(StatusCodes.Status429TooManyRequests, $"Too many wrong passwords. Wait {minutes} min and try again."),
                _ => Page(StatusCodes.Status401Unauthorized, wait > TimeSpan.Zero ? $"Wrong password. Wait {minutes} min before the next try." : "Wrong password."),
            };
        });

        // Reached only from this computer: with no password the gate lets nobody else this far.
        routes.MapGet("/new-password", (SignInStore store) =>
            store.ResetPending ? Page(StatusCodes.Status200OK, choosing: true) : Results.Redirect("/"));

        routes.MapPost("/new-password", async (HttpContext context, SignInStore store, IAntiforgery antiforgery) =>
        {
            if (!store.ResetPending || !await antiforgery.IsRequestValidAsync(context)) return Results.Redirect("/new-password");

            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var password = form["password"].ToString();
            if (password != form["repeat"].ToString()) return Page(StatusCodes.Status400BadRequest, "The two passwords differ.", choosing: true);
            try
            {
                store.Set(password);
            }
            catch (Exception ex) when (ex is YomiException or IOException or UnauthorizedAccessException)
            {
                return Page(StatusCodes.Status400BadRequest, ex.Message, choosing: true);
            }

            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, SignInSession.Create(store.Stamp!),
                new AuthenticationProperties { IsPersistent = true });
            return Results.Redirect("/");
        });

        routes.MapGet("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/login");
        });
    }

    private static RazorComponentResult<SignInDocument> Page(int status, string? error = null, bool noPassword = false, bool choosing = false) =>
        new(new { Error = error, NoPassword = noPassword, Choosing = choosing }) { StatusCode = status };
}
