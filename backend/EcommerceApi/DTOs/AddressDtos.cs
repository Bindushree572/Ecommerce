using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.DTOs
{
    public class SaveAddressDto
    {
        [Required, MaxLength(100)] public string FullName { get; set; } = string.Empty;
        [Required, RegularExpression(@"^[6-9]\d{9}$", ErrorMessage = "Enter a valid 10-digit mobile number.")]
        public string Phone { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string Line1 { get; set; } = string.Empty;
        [MaxLength(200)] public string? Line2 { get; set; }
        [Required, MaxLength(80)] public string City { get; set; } = string.Empty;
        [Required, MaxLength(80)] public string State { get; set; } = string.Empty;
        [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "Enter a valid 6-digit pincode.")]
        public string Pincode { get; set; } = string.Empty;
        public bool IsDefault { get; set; }
    }

    public class AddressResponseDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Line1 { get; set; } = string.Empty;
        public string? Line2 { get; set; }
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string Pincode { get; set; } = string.Empty;
        public bool IsDefault { get; set; }
    }
}