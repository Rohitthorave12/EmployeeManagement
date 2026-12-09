using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Web.Services.Notifications
{
    public sealed class EmailNotificationProvider : INotificationProvider
    {
        private readonly SmtpSettings _settings;
        private readonly ILogger<EmailNotificationProvider> _logger;

        public EmailNotificationProvider(
            IOptions<SmtpSettings> settings,
            ILogger<EmailNotificationProvider> logger)
        {
            _settings = settings.Value;
            _logger = logger;
        }

        public string Channel => "Email";

        public async Task<NotificationDeliveryResult> NotifyAsync(
            EmployeeNotificationEvent notificationEvent,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_settings.Host) ||
                string.IsNullOrWhiteSpace(_settings.SenderEmail) ||
                string.IsNullOrWhiteSpace(notificationEvent.Email) ||
            _settings.Port is < 1 or > 65535 ||
            (!string.IsNullOrWhiteSpace(_settings.UserName) &&
             string.IsNullOrWhiteSpace(_settings.Password)))
            {
                _logger.LogWarning(
                    "Email notification is unavailable because SMTP settings are incomplete.");
                return new NotificationDeliveryResult(Channel, "NotConfigured", "SMTP settings are incomplete.");
            }

            try
            {
                using var message = new MailMessage(_settings.SenderEmail, notificationEvent.Email)
                {
                    Subject = $"Employee Management: {notificationEvent.EventType}",
                    Body = $"{notificationEvent.EventType}: {notificationEvent.EmployeeName}"
                };
                using var client = new SmtpClient(_settings.Host, _settings.Port)
                {
                    EnableSsl = _settings.EnableSsl,
                    UseDefaultCredentials = false
                };

                if (!string.IsNullOrWhiteSpace(_settings.UserName))
                {
                    client.Credentials = new NetworkCredential(
                        _settings.UserName,
                        _settings.Password);
                }

                await client.SendMailAsync(message, cancellationToken);
                return new NotificationDeliveryResult(Channel, "Sent");
            }
            catch (SmtpException exception)
            {
                _logger.LogError(
                    exception,
                    "SMTP delivery failed for employee notification event {EventType}.",
                    notificationEvent.EventType);
                return new NotificationDeliveryResult(Channel, "Failed", exception.Message);
            }
            catch (InvalidOperationException exception)
            {
                _logger.LogError(
                    exception,
                    "SMTP delivery could not be started for employee notification event {EventType}.",
                    notificationEvent.EventType);
                return new NotificationDeliveryResult(Channel, "Failed", exception.Message);
            }
        }
    }
}
