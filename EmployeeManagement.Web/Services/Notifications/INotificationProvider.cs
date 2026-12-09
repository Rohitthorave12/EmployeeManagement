namespace EmployeeManagement.Web.Services.Notifications
{
    public interface INotificationProvider
    {
        string Channel { get; }

        Task<NotificationDeliveryResult> NotifyAsync(
            EmployeeNotificationEvent notificationEvent,
            CancellationToken cancellationToken);
    }
}
