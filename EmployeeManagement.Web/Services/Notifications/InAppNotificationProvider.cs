using EmployeeManagement.Web.Data;
using EmployeeManagement.Web.Models;

namespace EmployeeManagement.Web.Services.Notifications
{
    public sealed class InAppNotificationProvider : INotificationProvider
    {
        private readonly ApplicationDbContext _context;

        public InAppNotificationProvider(ApplicationDbContext context)
        {
            _context = context;
        }

        public string Channel => "InApp";

        public async Task<NotificationDeliveryResult> NotifyAsync(
            EmployeeNotificationEvent notificationEvent,
            CancellationToken cancellationToken)
        {
            var notification = new Notification
            {
                EventType = notificationEvent.EventType,
                Message = $"{notificationEvent.EventType}: {notificationEvent.EmployeeName}",
                EmployeeId = notificationEvent.EmployeeId,
                EmployeeName = notificationEvent.EmployeeName,
                RecipientEmail = notificationEvent.Email,
                CreatedAtUtc = notificationEvent.CreatedAtUtc,
                IsRead = false,
                EmailStatus = "Pending"
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync(cancellationToken);

            return new NotificationDeliveryResult(
                Channel,
                "Saved",
                NotificationId: notification.NotificationId);
        }
    }
}
