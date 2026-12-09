

namespace EmployeeManagement.Web.Models
{
    public class Location
    {
        public int LocationId { get; set; }
        public string Pincode { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
    }
}