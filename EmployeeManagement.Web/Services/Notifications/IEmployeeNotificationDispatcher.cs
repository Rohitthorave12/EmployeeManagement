namespace EmployeeManagement.Web.Services.Notifications
{
    public interface IEmployeeNotificationDispatcher
    {
        Task DispatchAsync(EmployeeNotificationEvent notificationEvent);
    }
}
