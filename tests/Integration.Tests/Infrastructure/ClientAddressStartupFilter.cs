using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>
/// Test only (spec 0017, plan R6): TestServer requests carry no client address. Before the app's pipeline (so before forwarded headers),
/// this sets the connection's remote address from <c>X-Test-Client-Address</c>, or — without the header — to an address of its own for
/// every request, so the production limit of 20 sign-ins per address and minute never meets the other tests.
/// </summary>
public sealed class ClientAddressStartupFilter : IStartupFilter
{
    public const string HeaderName = "X-Test-Client-Address";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.TryGetValue(HeaderName, out var value)
                    ? IPAddress.Parse(value.ToString())
                    : new IPAddress(Guid.NewGuid().ToByteArray());
                return nextMiddleware(context);
            });
            next(app);
        };
}
