using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QTKD.Application.Features.Signatures;
using QTKD.Infrastructure.Signatures;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class SigningConfigurationTests
{
    [Theory]
    [InlineData("Development", true, true)]
    [InlineData("Development", false, false)]
    [InlineData("Production", true, false)]
    [InlineData("Testing", true, false)]
    public void Console_signing_links_are_available_only_when_explicitly_enabled_in_Development(string environment, bool requested, bool enabled)
    {
        using var original = new ApiFactory { EnvironmentName = environment };
        using var configured = original.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Signing:DevelopmentPrintLinks"] = requested.ToString(),
                ["SigningMail:Enabled"] = "false",
                // Even a direct attempt to set the internal options property must not enable it in Production.
                ["SigningMail:PrintLinksToConsole"] = "true"
            }));
            builder.ConfigureTestServices(services =>
            {
                foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IHostedService) &&
                    d.ImplementationType?.Name is "SigningMailWorker" or "ContractLifecycleWorker").ToArray())
                    services.Remove(descriptor);
            });
        });
        var options = configured.Services.GetRequiredService<IOptions<SigningMailOptions>>().Value;
        Assert.Equal(enabled, options.PrintLinksToConsole);
        Assert.Equal(enabled, options.IsConfigured());
        Assert.Equal(enabled, configured.Services.GetRequiredService<ISigningMailSender>() is DevelopmentSigningMailSender);
    }

    [Fact]
    public async Task Development_sender_prints_the_actual_whiteboard_link_without_SMTP_or_the_rest_of_the_mail()
    {
        var log = new CapturedLog();
        var sender = new DevelopmentSigningMailSender(log);
        const string link = "https://localhost:7156/api/v1/signing/public/test-token";
        await sender.Send("recipient@example.test", "private document title\nOpen the link:\n" + link + "\nExpiry", default);
        Assert.Contains(link, Assert.Single(log.Messages));
        Assert.DoesNotContain("private document title", log.Messages[0]);
        Assert.DoesNotContain("recipient@example.test", log.Messages[0]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.Send("recipient@example.test", "missing URL", default));
    }

    private sealed class CapturedLog : ILogger<DevelopmentSigningMailSender>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, error));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Signing_reuses_the_OTP_relay_only_when_no_separate_signing_relay_is_configured(bool separate)
    {
        using var original = new ApiFactory();
        using var configured = original.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["Signing:PublicBaseUrl"] = "https://sign.example.test",
                ["PasswordRecovery:Smtp:Enabled"] = "true",
                ["PasswordRecovery:Smtp:Host"] = "otp.example.test",
                ["PasswordRecovery:Smtp:From"] = "otp@example.test",
                ["PasswordRecovery:Smtp:Username"] = "otp-user",
                ["PasswordRecovery:Smtp:Password"] = "synthetic-test-password"
            };
            if (separate)
            {
                values["SigningMail:Enabled"] = "true";
                values["SigningMail:Host"] = "sign.example.test";
                values["SigningMail:From"] = "sign@example.test";
            }
            config.AddInMemoryCollection(values);
        }));
        var mail = configured.Services.GetRequiredService<IOptions<SigningMailOptions>>().Value;
        Assert.True(mail.IsConfigured());
        Assert.Equal(separate ? "sign.example.test" : "otp.example.test", mail.Host);
        Assert.Equal(separate ? "" : "otp-user", mail.Username);
        Assert.Equal(separate ? "" : "synthetic-test-password", mail.Password);
        Assert.Equal("https://sign.example.test", configured.Services.GetRequiredService<SigningOptions>().PublicBaseUrl);
    }

    [Theory]
    [InlineData(false, "smtp.example.test", 587, "from@example.test", "", "")]
    [InlineData(true, "", 587, "from@example.test", "", "")]
    [InlineData(true, "smtp.example.test", 0, "from@example.test", "", "")]
    [InlineData(true, "smtp.example.test", 587, "invalid-address", "", "")]
    [InlineData(true, "smtp.example.test", 587, "from@example.test", "user", "")]
    public void Incomplete_SMTP_configuration_cannot_accept_a_signing_request(bool enabled, string host, int port, string from, string username, string password)
    {
        Assert.False(new SigningMailOptions { Enabled = enabled, Host = host, Port = port, From = from, Username = username, Password = password }.IsConfigured());
    }
}
