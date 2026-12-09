using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EmployeeManagement.Web.ViewModels
{
    public class EmployeeEditViewModel
    {
        public int EmployeeId { get; set; }

        [Required(ErrorMessage = "Employee Name is required.")]
        [StringLength(100)]
        public string EmployeeName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid Email Address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a department.")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a valid department.")]
        public int DepartmentId { get; set; }

        [Required(ErrorMessage = "Pincode is required.")]
        [RegularExpression(@"^[0-9]{6}$", ErrorMessage = "Enter a valid 6-digit pincode.")]
        public string Pincode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Select a city or locality.")]
        [Range(1, int.MaxValue, ErrorMessage = "Select a valid city or locality.")]
        public int? LocationId { get; set; }

        [BindNever]
        public List<SelectListItem> Cities { get; set; } = new();

        [BindNever]
        public string State { get; set; } = string.Empty;

        [BindNever]
        public string Country { get; set; } = string.Empty;

        [BindNever]
        public string? ExistingPhotoPath { get; set; }

        public IFormFile? Photo { get; set; }

        public List<EmployeeExperienceViewModel> Experiences { get; set; } = new();
    }
}
