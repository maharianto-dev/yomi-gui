using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace YomiGui.Services.SignIn;

/// <summary>
/// A page that is already open keeps its connection, so every action on it is checked again. Changing the
/// password, removing it or resetting it therefore also shuts out pages opened with the old one.
/// </summary>
public sealed class SignInCircuitGuard(SignInStore store, AuthenticationStateProvider authentication, NavigationManager navigation)
    : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            if (SignInSession.MayContinue((await authentication.GetAuthenticationStateAsync()).User, store))
            {
                await next(context);
                return;
            }

            navigation.NavigateTo("logout", forceLoad: true);
        };
}
