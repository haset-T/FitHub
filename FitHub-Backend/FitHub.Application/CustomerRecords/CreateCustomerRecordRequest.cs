using System.ComponentModel.DataAnnotations;

namespace FitHub.Application.CustomerRecords;

public record CreateCustomerRecordRequest(
    [Required(ErrorMessage = "Please enter the customer's full name.")]
    [StringLength(100, ErrorMessage = "Full name can be at most 100 characters.")]
    string FullName,

    [Required(ErrorMessage = "Please enter a phone number.")]
    [StringLength(30, ErrorMessage = "Phone number can be at most 30 characters.")]
    string Phone,

    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(256, ErrorMessage = "Email can be at most 256 characters.")]
    string? Email);
