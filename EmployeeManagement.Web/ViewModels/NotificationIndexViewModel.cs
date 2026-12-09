namespace EmployeeManagement.Web.ViewModels
{
    public class NotificationIndexViewModel
    {
        public IReadOnlyList<NotificationListItemViewModel> Notifications { get; set; } =
            Array.Empty<NotificationListItemViewModel>();

        public int UnreadCount { get; set; }
    }

    public class NotificationListItemViewModel
    {
        public int NotificationId { get; set; }

        public string EventType { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public int? EmployeeId { get; set; }

        public string EmployeeName { get; set; } = string.Empty;

        public string? RecipientEmail { get; set; }

        public string EmailStatus { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; }

        public bool IsRead { get; set; }
    }
}
