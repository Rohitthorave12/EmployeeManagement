using System.ComponentModel.DataAnnotations;

namespace EmployeeManagement.Web.Models
{
    public class Notification
    {
        public int NotificationId { get; set; }

        [StringLength(50)]
        public string EventType { get; set; } = string.Empty;

        [StringLength(500)]
        public string Message { get; set; } = string.Empty;

        public int? EmployeeId { get; set; }

        [StringLength(100)]
        public string EmployeeName { get; set; } = string.Empty;

        [EmailAddress]
        [StringLength(254)]
        public string? RecipientEmail { get; set; }

        [StringLength(30)]
        public string EmailStatus { get; set; } = "Pending";

        [StringLength(500)]
        public string? EmailError { get; set; }

        public DateTime CreatedAtUtc { get; set; }

        public bool IsRead { get; set; }
    }
}
