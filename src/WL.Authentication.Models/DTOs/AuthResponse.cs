using System;
using System.Collections.Generic;
using System.Text;

namespace WL.Authentication.Models.DTOs
{
    public class AuthResponse
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public UserDto? User { get; set; }
        public bool RequiresVerification { get; set; }
        public bool Requires2FA { get; set; }
    }
}
