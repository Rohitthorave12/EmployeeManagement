namespace EmployeeManagement.Web.Services.Notifications
{
    public sealed record NotificationDeliveryResult(
        string Channel,
        string Status,
        string? Error = null,
        int? NotificationId = null);
}
