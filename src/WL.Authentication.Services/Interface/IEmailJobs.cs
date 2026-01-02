using System;

namespace WL.Authentication.Services.Interface;

public interface IEmailJobs
{
    void EnqueueVerificationEmail(string email, string code, string firstName);
    void EnqueuePasswordResetEmail(string email, string code, string firstName);
    void EnqueueWelcomeEmail(string email, string firstName);
}