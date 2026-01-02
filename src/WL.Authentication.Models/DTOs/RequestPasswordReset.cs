using System.ComponentModel.DataAnnotations;

namespace WL.Authentication.Models.DTOs
{
    public class RequestPasswordReset
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Subdomain { get; set; } = string.Empty;
    }
}
