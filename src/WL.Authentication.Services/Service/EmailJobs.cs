using Hangfire;
using Microsoft.Extensions.Logging;
using WL.Authentication.Services.Interface;

namespace WL.Authentication.Services.Service;

public class EmailJobs : IEmailJobs
{
    private readonly ILogger<EmailJobs> _logger;
    private readonly IBackgroundJobClient _backgroundJobClient;

    public EmailJobs(ILogger<EmailJobs> logger, IBackgroundJobClient backgroundJobClient)
    {
        _logger = logger;
        _backgroundJobClient = backgroundJobClient;
    }

    public void EnqueueVerificationEmail(string email, string code, string firstName)
    {
        _backgroundJobClient.Enqueue<IEmailService>(x =>
            x.SendVerificationEmailAsync(email, code, firstName));

        _logger.LogInformation("Queued verification email for {Email}", email);
    }

    public void EnqueuePasswordResetEmail(string email, string code, string firstName)
    {
        _backgroundJobClient.Enqueue<IEmailService>(x =>
            x.SendPasswordResetEmailAsync(email, code, firstName));

        _logger.LogInformation("Queued password reset email for {Email}", email);
    }

    public void EnqueueWelcomeEmail(string email, string firstName)
    {
        _backgroundJobClient.Enqueue<IEmailService>(x =>
            x.SendWelcomeEmailAsync(email, firstName));

        _logger.LogInformation("Queued welcome email for {Email}", email);
    }
}