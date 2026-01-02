using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace WL.Authentication.Models.DTOs
{
    public class RegisterRequest
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Phone]
        public string? PhoneNumber { get; set; }

        [Required, MinLength(8)]
        public string Password { get; set; } = string.Empty;

        public string? FirstName { get; set; }
        public string? LastName { get; set; }

        [Required]
        public string Subdomain { get; set; } = string.Empty; // Tenant subdomain

        /// <summary>
        /// Optional role name (defaults to "Customer" if not specified).
        /// Examples: "Customer", "Admin", "Manager", "Employee"
        /// </summary>
        [MaxLength(50)]
        public string RoleName { get; set; } = "Customer";
    }
}
