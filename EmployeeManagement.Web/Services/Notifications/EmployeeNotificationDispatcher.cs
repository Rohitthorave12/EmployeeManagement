using EmployeeManagement.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Web.Services.Notifications
{
    public sealed class EmployeeNotificationDispatcher : IEmployeeNotificationDispatcher
    {
        private readonly ApplicationDbContext _context;
        private readonly IEnumerable<INotificationProvider> _providers;
        private readonly ILogger<EmployeeNotificationDispatcher> _logger;

        public EmployeeNotificationDispatcher(
            ApplicationDbContext context,
            IEnumerable<INotificationProvider> providers,
            ILogger<EmployeeNotificationDispatcher> logger)
        {
            _context = context;
            _providers = providers;
            _logger = logger;
        }

        public async Task DispatchAsync(EmployeeNotificationEvent notificationEvent)
        {
            int? inAppNotificationId = null;
            NotificationDeliveryResult? emailResult = null;

            foreach (var provider in _providers)
            {
                try
                {
                    var result = await provider.NotifyAsync(
                        notificationEvent,
                        CancellationToken.None);

                    if (provider.Channel == "InApp")
                    {
                        inAppNotificationId = result.NotificationId;
                    }
                    else if (provider.Channel == "Email")
                    {
                        emailResult = result;
                    }
                }
                catch (Exception exception)
                {
                    _logger.LogError(
                        exception,
                        "{Channel} notification failed for employee event {EventType}; employee changes remain saved.",
                        provider.Channel,
                        notificationEvent.EventType);

                    if (provider.Channel == "Email")
                    {
                        emailResult = new NotificationDeliveryResult(
                            provider.Channel,
                            "Failed",
                            "Email delivery failed. Check application logs.");
                    }
                }
            }

            if (inAppNotificationId is null)
            {
                return;
            }

            try
            {
                var notification = await _context.Notifications
                    .SingleOrDefaultAsync(item => item.NotificationId == inAppNotificationId.Value);

                if (notification is null)
                {
                    return;
                }

                notification.EmailStatus = emailResult?.Status ?? "Unavailable";
                notification.EmailError = emailResult?.Error is { Length: > 500 } error
                    ? error[..500]
                    : emailResult?.Error;
                await _context.SaveChangesAsync();
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Email status could not be saved for notification {NotificationId}.",
                    inAppNotificationId);
            }
        }
    }
}
