namespace WL.Authentication.Models.DTOs
{
    public class ResendOtpRequest
    {
        public string Identifier { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
    }
}
