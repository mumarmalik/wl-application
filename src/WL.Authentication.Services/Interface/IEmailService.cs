using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace WL.Authentication.Services.Interface;

public interface IEmailService
{
    Task SendVerificationEmailAsync(string to, string code, string firstName);
    Task SendPasswordResetEmailAsync(string to, string code, string firstName);
    Task SendWelcomeEmailAsync(string to, string firstName);
}

