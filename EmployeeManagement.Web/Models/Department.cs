using System.ComponentModel.DataAnnotations;

namespace EmployeeManagement.Web.Models
{
    public class Department
    {
        public int DepartmentId { get; set; }
        [Required]
        [StringLength(100)]
        public string DepartmentName { get; set; } = string.Empty;
        public ICollection<Employee> Employees { get; set; } = new List<Employee>();
    }

}