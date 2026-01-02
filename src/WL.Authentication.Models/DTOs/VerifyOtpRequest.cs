using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace WL.Authentication.Models.DTOs
{
    public class VerifyOtpRequest
    {
        [Required]
        public string Identifier { get; set; } = string.Empty;

        [Required]
        public string Code { get; set; } = string.Empty;

        [Required]
        public string Purpose { get; set; } = string.Empty;

        [Required]
        public string Subdomain { get; set; } = string.Empty;
    }
}
