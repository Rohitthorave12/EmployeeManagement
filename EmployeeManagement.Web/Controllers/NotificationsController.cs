using System.Data.Common;
using EmployeeManagement.Web.Data;
using EmployeeManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Web.Controllers
{
    [Authorize]
    public class NotificationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<NotificationsController> _logger;

        public NotificationsController(
            ApplicationDbContext context,
            ILogger<NotificationsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            try
            {
                var notifications = await _context.Notifications
                    .AsNoTracking()
                    .OrderByDescending(notification => notification.CreatedAtUtc)
                    .Take(100)
                    .Select(notification => new NotificationListItemViewModel
                    {
                        NotificationId = notification.NotificationId,
                        EventType = notification.EventType,
                        Message = notification.Message,
                        EmployeeId = notification.EmployeeId,
                        EmployeeName = notification.EmployeeName,
                        RecipientEmail = notification.RecipientEmail,
                        EmailStatus = notification.EmailStatus,
                        CreatedAtUtc = notification.CreatedAtUtc,
                        IsRead = notification.IsRead
                    })
                    .ToListAsync();

                var unreadCount = await _context.Notifications
                    .CountAsync(notification => !notification.IsRead);

                return View(new NotificationIndexViewModel
                {
                    Notifications = notifications,
                    UnreadCount = unreadCount
                });
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while loading notifications.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Notifications are temporarily unavailable.");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkRead(int id)
        {
            if (id <= 0)
            {
                return NotFound();
            }

            try
            {
                var notification = await _context.Notifications
                    .SingleOrDefaultAsync(item => item.NotificationId == id);

                if (notification is null)
                {
                    return NotFound();
                }

                if (!notification.IsRead)
                {
                    notification.IsRead = true;
                    await _context.SaveChangesAsync();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Database update failed while marking notification {NotificationId} as read.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "The notification status could not be updated.");
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database operation failed while marking notification {NotificationId} as read.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Notifications are temporarily unavailable.");
            }
        }
    }
}
