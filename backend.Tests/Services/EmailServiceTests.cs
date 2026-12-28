using ECommerceAI.Services.Implementations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;

namespace backend.Tests.Services
{
    /// <summary>D03: mã OTP không được lọt vào log/console ngoài môi trường Development</summary>
    [Collection("console")]
    public class EmailServiceTests
    {
        private const string Otp = "483920";

        private sealed class CapturingLogger : ILogger<EmailService>
        {
            public List<string> Lines { get; } = new();
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => Lines.Add(formatter(state, exception));
        }

        private static async Task<(string log, string console)> Send(string environment)
        {
            var logger = new CapturingLogger();
            var env = new Mock<IHostEnvironment>();
            env.SetupGet(e => e.EnvironmentName).Returns(environment);
            // Không cấu hình email -> SendAsync chỉ cảnh báo rồi trả true, không gọi ra ngoài
            var service = new EmailService(new ConfigurationBuilder().Build(), logger, Mock.Of<IHttpClientFactory>(), env.Object);

            var original = Console.Out;
            var captured = new StringWriter();
            Console.SetOut(captured);
            try { Assert.True(await service.SendOTPEmailAsync("bob@example.com", Otp, "signup")); }
            finally { Console.SetOut(original); }

            return (string.Join("\n", logger.Lines), captured.ToString());
        }

        [Theory]
        [InlineData("Production")]
        [InlineData("Staging")]
        [InlineData("")]
        public async Task Otp_never_appears_in_log_or_console_outside_development(string environment)
        {
            var (log, console) = await Send(environment);

            Assert.DoesNotContain(Otp, log);
            Assert.DoesNotContain(Otp, console);
        }

        [Fact]
        public async Task Otp_is_logged_in_development_only_through_the_logger_not_the_console()
        {
            var (log, console) = await Send("Development");

            Assert.Contains(Otp, log);
            Assert.DoesNotContain(Otp, console);
        }
    }

    [CollectionDefinition("console", DisableParallelization = true)]
    public class ConsoleCollection { }
}
