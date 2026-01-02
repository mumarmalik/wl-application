using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace WL.Authentication.Models.DTOs
{
    public class SocialLoginRequest
    {
        [Required]
        public string Provider { get; set; } = string.Empty; // Google, Facebook, Apple

        [Required]
        public string ProviderId { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        public string? FirstName { get; set; }
        public string? LastName { get; set; }

        [Required]
        public string Subdomain { get; set; } = string.Empty;
    }
}
