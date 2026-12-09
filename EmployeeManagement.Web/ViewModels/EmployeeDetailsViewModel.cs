namespace EmployeeManagement.Web.ViewModels
{
    public class EmployeeDetailsViewModel
    {
        public int EmployeeId { get; set; }

        public string EmployeeName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string DepartmentName { get; set; } = string.Empty;

        public string Pincode { get; set; } = string.Empty;

        public string City { get; set; } = string.Empty;

        public string State { get; set; } = string.Empty;

        public string Country { get; set; } = string.Empty;

        public string? PhotoPath { get; set; }

        public IReadOnlyList<EmployeeExperienceViewModel> Experiences { get; set; } =
            Array.Empty<EmployeeExperienceViewModel>();
    }
}
