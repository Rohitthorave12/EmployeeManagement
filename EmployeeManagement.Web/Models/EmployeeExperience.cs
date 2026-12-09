

namespace EmployeeManagement.Web.Models
{
    public class EmployeeExperience
    {
       public int ExperienceId { get; set; }
       public string CompanyName { get; set; } = string.Empty;
       public string Designation { get; set; } = string.Empty;
       public string JobDescription { get; set; } = string.Empty;
       public DateTime StartDate { get; set; }
       public DateTime? EndDate { get; set; }
       public int EmployeeId { get; set; }
       public Employee? Employee { get; set; } 
    }
}