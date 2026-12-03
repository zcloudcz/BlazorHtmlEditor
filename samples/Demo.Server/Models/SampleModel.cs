using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Demo.Server.Models;

public class SampleModel
{
    [Display(Name = "First Name", Description = "Customer's first name")]
    public string FirstName { get; set; } = string.Empty;

    [Display(Name = "Last Name", Description = "Customer's last name")]
    public string LastName { get; set; } = string.Empty;

    [Display(Name = "Email", Description = "Customer's email address")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Phone", Description = "Customer's phone number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [Display(Name = "Address", Description = "Street address")]
    public string Address { get; set; } = string.Empty;

    [Display(Name = "City", Description = "City name")]
    public string City { get; set; } = string.Empty;

    [Display(Name = "Postal Code", Description = "ZIP or postal code")]
    public string PostalCode { get; set; } = string.Empty;

    [Display(Name = "Country", Description = "Country name")]
    public string Country { get; set; } = string.Empty;

    [Display(Name = "Birth Date", Description = "Date of birth")]
    public DateTime BirthDate { get; set; }

    [Display(Name = "Is Active", Description = "Whether the customer is active")]
    public bool IsActive { get; set; }

    [Display(Name = "Account Balance", Description = "Current account balance")]
    public decimal AccountBalance { get; set; }

    [Display(Name = "Orders", Description = "List of customer orders")]
    public List<string> Orders { get; set; } = new();

    [Display(Name = "Notes", Description = "Additional notes about the customer")]
    public string Notes { get; set; } = string.Empty;
}
