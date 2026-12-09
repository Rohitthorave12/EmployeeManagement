using System.ComponentModel.DataAnnotations;

namespace EmployeeManagement.Web.Models
{
    public class Employee
    {
        public int EmployeeId { get; set; }
        [Required]
        [StringLength(100)]
        public string EmployeeName { get; set; } = string.Empty;
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
        public int DepartmentId { get; set; }
        public Department? Department { get; set; } 
        public int LocationId { get; set; }
        public Location? Location { get; set; }
        public string? Photopath { get; set; }
        public ICollection<EmployeeExperience>? EmployeeExperiences { get; set; }
    }
}