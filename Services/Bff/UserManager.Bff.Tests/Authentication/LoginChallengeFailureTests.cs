using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using UserManager.Bff.Tests.Fixtures;

namespace UserManager.Bff.Tests.Authentication;

public sealed class LoginChallengeFailureTests : IClassFixture<BffFactory>
{
    private const string UnavailableLoginHome = "/?login=indisponivel";

    private readonly BffFactory _bff;

    public LoginChallengeFailureTests(BffFactory bff)
    {
        _bff = bff;
    }

    [Fact]
    public async Task Login_WhenKeycloakRejectsPushedAuthorization_RedirectsHomeAsUnavailable()
    {
        // Arrange
        var bff = _bff.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                options.Configuration!.PushedAuthorizationRequestEndpoint = "https://keycloak.test/par";
                options.Backchannel = new HttpClient(new RejectingPushedAuthorizationEndpoint());
            })));

        // Act
        var response = await bff.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false })
            .GetAsync("/bff/login?returnUrl=/contacts");

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(UnavailableLoginHome, response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Login_WhenKeycloakIsUnreachable_RedirectsHomeAsUnavailable()
    {
        // Arrange
        var bff = _bff.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                options.Configuration = null;
                options.ConfigurationManager = new UnreachableConfigurationManager();
            })));

        // Act
        var response = await bff.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false })
            .GetAsync("/bff/login?returnUrl=/contacts");

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(UnavailableLoginHome, response.Headers.Location!.ToString());
    }

    private sealed class RejectingPushedAuthorizationEndpoint : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(
                    """{"error":"invalid_request","error_description":"Authentication failed."}""",
                    Encoding.UTF8,
                    "application/json")
            });
    }

    private sealed class UnreachableConfigurationManager : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) =>
            throw new InvalidOperationException("IDX20803: Unable to obtain configuration from the identity provider.");

        public void RequestRefresh()
        {
        }
    }
}
