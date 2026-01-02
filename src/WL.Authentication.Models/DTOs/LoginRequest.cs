using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace WL.Authentication.Models.DTOs
{
    public class LoginRequest
    {
        [Required]
        public string Identifier { get; set; } = string.Empty; // Email or Phone

        [Required]
        public string Password { get; set; } = string.Empty;

        [Required]
        public string Subdomain { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }
}
