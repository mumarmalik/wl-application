using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Serilog;
using WL.Authentication.Data;
using WL.Authentication.Data.Repositories;
using WL.Authentication.Data.Interface;
using WL.Authentication.Services.Interface;
using WL.Authentication.Services.Service;
using StackExchange.Redis;
using Hangfire;
using Hangfire.MySql;
using OpenIddict.Validation.AspNetCore;
using Microsoft.OpenApi.Models;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
	.ReadFrom.Configuration(builder.Configuration)
	.Enrich.FromLogContext()
	.Enrich.WithMachineName()
	.Enrich.WithThreadId()
	.WriteTo.Console()
	.WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30)
	.CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
	c.SwaggerDoc("v1", new OpenApiInfo { Title = "WL Authentication API", Version = "v1" });
	c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
	{
		Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
		Name = "Authorization",
		In = ParameterLocation.Header,
		Type = SecuritySchemeType.Http,
		Scheme = "bearer",
		BearerFormat = "JWT"
	});
	c.AddSecurityRequirement(new OpenApiSecurityRequirement
	{
		{
			new OpenApiSecurityScheme
			{
				Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
			},
			Array.Empty<string>()
		}
	});
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
	options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));
	options.UseOpenIddict();
});

builder.Services.AddOpenIddict()
	.AddCore(options =>
	{
		options.UseEntityFrameworkCore()
			   .UseDbContext<ApplicationDbContext>();
	})
	.AddServer(options =>
	{
		// Configure endpoints
		// - /connect/token: OAuth2 token endpoint
		// - /connect/authorize: OAuth2 authorization endpoint
		// - /connect/userinfo: OIDC userinfo endpoint
		options.SetTokenEndpointUris("/connect/token")
			   .SetAuthorizationEndpointUris("/connect/authorize")
			   .SetUserinfoEndpointUris("/connect/userinfo");

		// Enable password, refresh and authorization code flows
		options.AllowPasswordFlow();
		options.AllowRefreshTokenFlow();
		options.AllowAuthorizationCodeFlow();

		// Register standard OpenID Connect scopes
		options.RegisterScopes(
			OpenIddict.Abstractions.OpenIddictConstants.Scopes.OpenId,
			OpenIddict.Abstractions.OpenIddictConstants.Scopes.Profile,
			OpenIddict.Abstractions.OpenIddictConstants.Scopes.Email,
			OpenIddict.Abstractions.OpenIddictConstants.Scopes.OfflineAccess,
			"roles");

		// Use development certificates for signing tokens (replace in production)
		options.AddDevelopmentEncryptionCertificate()
			   .AddDevelopmentSigningCertificate();

		 // Configure token lifetimes
		 options.SetAccessTokenLifetime(TimeSpan.FromMinutes(60));
		 options.SetRefreshTokenLifetime(TimeSpan.FromDays(14));
		 options.SetIdentityTokenLifetime(TimeSpan.FromMinutes(60));

		 // Configure revocation and introspection endpoints (handled by OpenIddict)
		 options.SetRevocationEndpointUris("/connect/revocation")
			 .SetIntrospectionEndpointUris("/connect/introspect");

		// Configure ASP.NET Core integration
		options.UseAspNetCore()
			   // Allow our custom TokenController to create tokens via SignIn
			   .EnableTokenEndpointPassthrough()
			   .EnableAuthorizationEndpointPassthrough()
			   // Disable HTTPS requirement in development
			   .DisableTransportSecurityRequirement();
	})
	.AddValidation(options =>
	{
		options.UseLocalServer();
		options.UseAspNetCore();
	});

// Configure JWT Bearer authentication
var jwtKey = builder.Configuration["Jwt:Key"] ?? "dev_super_secret_key_change_me";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "wl_auth";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "wl_auth_client";

// Use OpenIddict validation as the default authentication scheme
builder.Services.AddAuthentication(options =>
{
	options.DefaultScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
});

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
	options.AddPolicy("AllowAll", policy =>
	{
		var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? new[] { "http://localhost:3000" };
		policy.WithOrigins(origins)
			  .AllowCredentials()
			  .AllowAnyHeader()
			  .AllowAnyMethod();
	});
});

var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(ConnectionMultiplexer.Connect(redisConnection));

// Hangfire configuration: configure storage and server so service-based APIs work
builder.Services.AddHangfire(config =>
	config.UseRecommendedSerializerSettings()
		  .UseStorage(new MySqlStorage(connectionString, new MySqlStorageOptions { TablesPrefix = "Hangfire" })));
builder.Services.AddHangfireServer();

builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IRedisCacheService, RedisCacheService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IEmailJobs, EmailJobs>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<ISocialAuthService, SocialAuthService>();
builder.Services.AddScoped<ITokenRevocationService, WL.Authentication.API.Services.TokenRevocationService>();
// Authentication state service: tracks OTP/2FA verification across login and token endpoints
builder.Services.AddScoped<IAuthenticationStateService, AuthenticationStateService>();

var app = builder.Build();

// Seed a default OpenIddict client application (if not present)
using (var scope = app.Services.CreateScope())
{
    var provider = scope.ServiceProvider;
    var manager = provider.GetService<OpenIddict.Abstractions.IOpenIddictApplicationManager>();
    if (manager != null)
    {
        var exists = manager.FindByClientIdAsync("wl_default_client").GetAwaiter().GetResult();
        if (exists == null)
        {
            var descriptor = new OpenIddict.Abstractions.OpenIddictApplicationDescriptor
            {
                ClientId = "wl_default_client",
                ClientSecret = "wl_default_secret_change_in_prod",
                DisplayName = "WL Default Client"
            };

            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Permissions.Endpoints.Token);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Permissions.Endpoints.Revocation);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Permissions.Endpoints.Introspection);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Permissions.GrantTypes.Password);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Permissions.GrantTypes.RefreshToken);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Permissions.ResponseTypes.Code);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Scopes.Email);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Scopes.Profile);
            descriptor.Permissions.Add(OpenIddict.Abstractions.OpenIddictConstants.Scopes.OfflineAccess);

            manager.CreateAsync(descriptor).GetAwaiter().GetResult();
        }
    }
}

if (app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
	Authorization = new[] { new HangfireAuthorizationFilter() }
});
app.MapControllers();

app.Run();

public class HangfireAuthorizationFilter : Hangfire.Dashboard.IDashboardAuthorizationFilter
{
	public bool Authorize(Hangfire.Dashboard.DashboardContext context) => true;
}