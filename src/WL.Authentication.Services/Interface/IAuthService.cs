using System;
using System.Collections.Generic;
using System.Text;
using WL.Authentication.Models.DTOs;

namespace WL.Authentication.Services.Interface
{
    public interface IAuthService
    {
        Task<AuthResponse> RegisterAsync(RegisterRequest request);
        Task<AuthResponse> LoginAsync(LoginRequest request);
        Task<AuthResponse> VerifyOtpAsync(VerifyOtpRequest request);
        Task<bool> SendOtpAsync(string identifier, string purpose, Guid? userId = null);
        Task<AuthResponse> SocialLoginAsync(SocialLoginRequest request);
        Task<bool> RequestPasswordResetAsync(string email, string subdomain);
        Task<AuthResponse> ResetPasswordAsync(ResetPasswordRequest request);
        Task<bool> Enable2FAAsync(Guid userId);
        Task<bool> Disable2FAAsync(Guid userId);
    }
}
