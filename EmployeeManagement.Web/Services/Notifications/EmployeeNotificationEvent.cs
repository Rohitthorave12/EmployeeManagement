namespace EmployeeManagement.Web.Services.Notifications
{
    public sealed record EmployeeNotificationEvent(
        string EventType,
        int EmployeeId,
        string EmployeeName,
        string Email,
        DateTime CreatedAtUtc);
}
