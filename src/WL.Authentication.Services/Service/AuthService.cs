using Microsoft.Extensions.Logging;
using WL.Authentication.Data.Interface;
using WL.Authentication.Models.DTOs;
using WL.Authentication.Models.Entities;
using WL.Authentication.Services.Interface;
using BCrypt.Net;
namespace WL.Authentication.Services.Service
{
    public class AuthService : IAuthService
    {
        private readonly IRepository<User> _userRepo;
        private readonly IRepository<Tenant> _tenantRepo;
        private readonly IRepository<OTP> _otpRepo;
        private readonly IRepository<Role> _roleRepo;
        private readonly IRepository<UserRole> _userRoleRepo;
        private readonly IRedisCacheService _cache;
        private readonly IEmailJobs _emailJobs;
        private readonly ILogger<AuthService> _logger;

        public AuthService(
            IRepository<User> userRepo,
            IRepository<Tenant> tenantRepo,
            IRepository<OTP> otpRepo,
            IRepository<Role> roleRepo,
            IRepository<UserRole> userRoleRepo,
            IRedisCacheService cache,
            IEmailJobs emailJobs,
            ILogger<AuthService> logger)
        {
            _userRepo = userRepo;
            _tenantRepo = tenantRepo;
            _otpRepo = otpRepo;
            _roleRepo = roleRepo;
            _userRoleRepo = userRoleRepo;
            _cache = cache;
            _emailJobs = emailJobs;
            _logger = logger;
        }

        public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
        {
            var tenant = await _tenantRepo.GetFirstOrDefaultAsync(t => t.Subdomain == request.Subdomain && t.IsActive);
            if (tenant == null) return new AuthResponse { Success = false, Message = "Invalid tenant" };

            if (await _userRepo.ExistsAsync(u => u.Email == request.Email && u.TenantId == tenant.Id))
                return new AuthResponse { Success = false, Message = "Email already registered" };

            var user = new User
            {
                Email = request.Email,
                PhoneNumber = request.PhoneNumber,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                FirstName = request.FirstName,
                LastName = request.LastName,
                TenantId = tenant.Id,
                Provider = "Local",
                TwoFactorEnabled = false
            };

            await _userRepo.AddAsync(user);

            // ✨ FIXED: Look up role within the tenant (not global roles)
            var roleName = string.IsNullOrWhiteSpace(request.RoleName) ? "Customer" : request.RoleName;
            var role = await _roleRepo.GetFirstOrDefaultAsync(r => r.Name == roleName && r.TenantId == tenant.Id);
            
            // If role doesn't exist in tenant, try global role
            if (role == null)
            {
                role = await _roleRepo.GetFirstOrDefaultAsync(r => r.Name == roleName && r.TenantId == null);
            }

            if (role != null)
            {
                await _userRoleRepo.AddAsync(new UserRole { UserId = user.Id, RoleId = role.Id });
            }
            else
            {
                _logger.LogWarning("Role '{RoleName}' not found for tenant '{TenantId}'. User created without role assignment.", roleName, tenant.Id);
            }

            await _userRepo.SaveChangesAsync();
            await SendOtpAsync(user.Email, "EmailVerification", user.Id);

            var roles = await GetUserRolesAsync(user.Id);
            _logger.LogInformation("User registered: {Email}, TenantId: {TenantId}, Role: {RoleName}", user.Email, tenant.Id, roleName);

            return new AuthResponse
            {
                Success = true,
                Message = "Registration successful. Please verify your email.",
                RequiresVerification = true,
                User = MapToUserDto(user, tenant, roles)
            };
        }

        public async Task<AuthResponse> LoginAsync(LoginRequest request)
        {
            var tenant = await _tenantRepo.GetFirstOrDefaultAsync(t => t.Subdomain == request.Subdomain && t.IsActive);
            if (tenant == null) return new AuthResponse { Success = false, Message = "Invalid tenant" };

            var user = await _userRepo.GetFirstOrDefaultAsync(
                u => (u.Email == request.Identifier || u.PhoneNumber == request.Identifier) && u.TenantId == tenant.Id,
                u => u.UserRoles);

            if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
                return new AuthResponse { Success = false, Message = "Invalid credentials" };

            if (!user.IsActive) return new AuthResponse { Success = false, Message = "Account is deactivated" };

            if (user.TwoFactorEnabled)
            {
                await SendOtpAsync(user.Email, "TwoFactorAuth", user.Id);
                await _cache.SetAsync($"2fa:pending:{user.Id}", true, TimeSpan.FromMinutes(10));

                return new AuthResponse
                {
                    Success = true,
                    Message = "2FA code sent to your email",
                    RequiresVerification = true,
                    Requires2FA = true
                };
            }

            user.LastLoginAt = DateTime.UtcNow;
            await _userRepo.UpdateAsync(user);
            await _userRepo.SaveChangesAsync();

            var roles = await GetUserRolesAsync(user.Id);
            _logger.LogInformation("User logged in: {Email}", user.Email);

            return new AuthResponse
            {
                Success = true,
                Message = "Login successful",
                User = MapToUserDto(user, tenant, roles)
            };
        }

        public async Task<AuthResponse> VerifyOtpAsync(VerifyOtpRequest request)
        {
            var cachedOtp = await _cache.GetAsync<string>($"otp:{request.Identifier}:{request.Purpose}");

            if (cachedOtp != null && cachedOtp == request.Code)
            {
                await _cache.RemoveAsync($"otp:{request.Identifier}:{request.Purpose}");
                await UpdateUserVerificationStatus(request.Identifier, request.Purpose);

                _logger.LogInformation("OTP verified (cached): {Identifier}", request.Identifier);
                return new AuthResponse { Success = true, Message = "Verification successful" };
            }

            var otp = await _otpRepo.GetFirstOrDefaultAsync(
                o => o.Identifier == request.Identifier && o.Code == request.Code &&
                     o.Purpose == request.Purpose && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow);

            if (otp == null) return new AuthResponse { Success = false, Message = "Invalid or expired OTP" };

            otp.IsUsed = true;
            otp.UsedAt = DateTime.UtcNow;
            await _otpRepo.UpdateAsync(otp);
            await _otpRepo.SaveChangesAsync();

            await UpdateUserVerificationStatus(request.Identifier, request.Purpose);
            _logger.LogInformation("OTP verified: {Identifier}", request.Identifier);

            return new AuthResponse { Success = true, Message = "Verification successful" };
        }

        public async Task<bool> SendOtpAsync(string identifier, string purpose, Guid? userId = null)
        {
            var code = new Random().Next(100000, 999999).ToString();

            await _cache.SetAsync($"otp:{identifier}:{purpose}", code, TimeSpan.FromMinutes(10));

            var otp = new OTP
            {
                UserId = userId,
                Identifier = identifier,
                Code = code,
                Purpose = purpose,
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            };

            await _otpRepo.AddAsync(otp);
            await _otpRepo.SaveChangesAsync();

            var user = userId.HasValue ? await _userRepo.GetByIdAsync(userId.Value) : null;
            var firstName = user?.FirstName ?? "User";

            if (purpose == "PasswordReset")
                _emailJobs.EnqueuePasswordResetEmail(identifier, code, firstName);
            else
                _emailJobs.EnqueueVerificationEmail(identifier, code, firstName);

            _logger.LogInformation("OTP sent: {Identifier}, Purpose: {Purpose}", identifier, purpose);
            return true;
        }

        public async Task<AuthResponse> SocialLoginAsync(SocialLoginRequest request)
        {
            var tenant = await _tenantRepo.GetFirstOrDefaultAsync(t => t.Subdomain == request.Subdomain && t.IsActive);
            if (tenant == null) return new AuthResponse { Success = false, Message = "Invalid tenant" };

            var user = await _userRepo.GetFirstOrDefaultAsync(
                u => u.ProviderId == request.ProviderId && u.Provider == request.Provider && u.TenantId == tenant.Id,
                u => u.UserRoles);

            if (user == null)
            {
                user = new User
                {
                    Email = request.Email,
                    FirstName = request.FirstName,
                    LastName = request.LastName,
                    Provider = request.Provider,
                    ProviderId = request.ProviderId,
                    IsEmailVerified = true,
                    TenantId = tenant.Id
                };

                await _userRepo.AddAsync(user);
                var customerRole = await _roleRepo.GetFirstOrDefaultAsync(r => r.Name == "Customer" && r.TenantId == null);
                if (customerRole != null)
                    await _userRoleRepo.AddAsync(new UserRole { UserId = user.Id, RoleId = customerRole.Id });

                await _userRepo.SaveChangesAsync();
                _logger.LogInformation("New user via {Provider}: {Email}", request.Provider, request.Email);
            }

            user.LastLoginAt = DateTime.UtcNow;
            await _userRepo.UpdateAsync(user);
            await _userRepo.SaveChangesAsync();

            var roles = await GetUserRolesAsync(user.Id);

            return new AuthResponse
            {
                Success = true,
                Message = "Social login successful",
                User = MapToUserDto(user, tenant, roles)
            };
        }

        public async Task<bool> RequestPasswordResetAsync(string email, string subdomain)
        {
            var tenant = await _tenantRepo.GetFirstOrDefaultAsync(t => t.Subdomain == subdomain && t.IsActive);
            if (tenant == null) return false;

            var user = await _userRepo.GetFirstOrDefaultAsync(u => u.Email == email && u.TenantId == tenant.Id);
            if (user == null) return true;

            await SendOtpAsync(email, "PasswordReset", user.Id);
            return true;
        }

        public async Task<AuthResponse> ResetPasswordAsync(ResetPasswordRequest request)
        {
            var verifyResult = await VerifyOtpAsync(new VerifyOtpRequest
            {
                Identifier = request.Email,
                Code = request.Code,
                Purpose = "PasswordReset"
            });

            if (!verifyResult.Success) return verifyResult;

            var user = await _userRepo.GetFirstOrDefaultAsync(u => u.Email == request.Email);
            if (user == null) return new AuthResponse { Success = false, Message = "User not found" };

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepo.UpdateAsync(user);
            await _userRepo.SaveChangesAsync();

            _logger.LogInformation("Password reset: {Email}", request.Email);
            return new AuthResponse { Success = true, Message = "Password reset successful" };
        }

        public async Task<bool> Enable2FAAsync(Guid userId)
        {
            var user = await _userRepo.GetByIdAsync(userId);
            if (user == null) return false;

            user.TwoFactorEnabled = true;
            await _userRepo.UpdateAsync(user);
            await _userRepo.SaveChangesAsync();

            _logger.LogInformation("2FA enabled for user: {UserId}", userId);
            return true;
        }

        public async Task<bool> Disable2FAAsync(Guid userId)
        {
            var user = await _userRepo.GetByIdAsync(userId);
            if (user == null) return false;

            user.TwoFactorEnabled = false;
            await _userRepo.UpdateAsync(user);
            await _userRepo.SaveChangesAsync();

            _logger.LogInformation("2FA disabled for user: {UserId}", userId);
            return true;
        }

        private async Task UpdateUserVerificationStatus(string identifier, string purpose)
        {
            if (purpose == "EmailVerification")
            {
                var user = await _userRepo.GetFirstOrDefaultAsync(u => u.Email == identifier);
                if (user != null)
                {
                    user.IsEmailVerified = true;
                    await _userRepo.UpdateAsync(user);
                    await _userRepo.SaveChangesAsync();
                    _emailJobs.EnqueueWelcomeEmail(user.Email, user.FirstName ?? "User");
                }
            }
        }

        private async Task<List<string>> GetUserRolesAsync(Guid userId)
        {
            var userRoles = await _userRoleRepo.GetAllAsync(ur => ur.UserId == userId, ur => ur.Role);
            return userRoles.Select(ur => ur.Role.Name).ToList();
        }

        private UserDto MapToUserDto(User user, Tenant tenant, List<string> roles) => new()
        {
            Id = user.Id,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            FirstName = user.FirstName,
            LastName = user.LastName,
            IsEmailVerified = user.IsEmailVerified,
            IsPhoneVerified = user.IsPhoneVerified,
            TwoFactorEnabled = user.TwoFactorEnabled,
            Roles = roles,
            TenantName = tenant.CompanyName
        };
    }
}
