
using System.Data.Common;
using EmployeeManagement.Web.Data;
using EmployeeManagement.Web.Models;
using EmployeeManagement.Web.Services;
using EmployeeManagement.Web.Services.Notifications;
using EmployeeManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Web.Controllers
{
    [Authorize]
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EmployeePhotoStorage _photoStorage;
        private readonly ILogger<EmployeeController> _logger;
        private readonly IEmployeeNotificationDispatcher _notificationDispatcher;

        private const long MaxPhotoSize = 2 * 1024 * 1024;
        private static readonly string[] AllowedPhotoExtensions =
        {
            ".jpg", ".jpeg", ".png"
        };

        public EmployeeController(
            ApplicationDbContext context,
            EmployeePhotoStorage photoStorage,
            ILogger<EmployeeController> logger,
            IEmployeeNotificationDispatcher notificationDispatcher)
        {
            _context = context;
            _photoStorage = photoStorage;
            _logger = logger;
            _notificationDispatcher = notificationDispatcher;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? searchTerm,
            int? departmentId,
            int page = 1,
            int pageSize = 10)
        {
            searchTerm = searchTerm?.Trim();
            if (string.IsNullOrEmpty(searchTerm))
            {
                searchTerm = null;
            }

            if (departmentId.HasValue && departmentId.Value <= 0)
            {
                departmentId = null;
            }

            if (pageSize is not (10 or 20 or 50))
            {
                pageSize = 10;
            }

            var query = _context.Employees.AsNoTracking();
            if (searchTerm is not null)
            {
                query = query.Where(e =>
                    e.EmployeeName.Contains(searchTerm) ||
                    e.Email.Contains(searchTerm));
            }

            if (departmentId.HasValue)
            {
                query = query.Where(e => e.DepartmentId == departmentId.Value);
            }

            try
            {
                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
                var currentPage = Math.Clamp(page, 1, Math.Max(totalPages, 1));

                var employees = await query
                    .OrderBy(e => e.EmployeeId)
                    .Skip((currentPage - 1) * pageSize)
                    .Take(pageSize)
                    .Select(e => new EmployeeListViewModel
                    {
                        EmployeeId = e.EmployeeId,
                        EmployeeName = e.EmployeeName,
                        Email = e.Email,
                        DepartmentName = e.Department == null
                            ? string.Empty
                            : e.Department.DepartmentName,
                        City = e.Location == null
                            ? string.Empty
                            : e.Location.City,
                        State = e.Location == null
                            ? string.Empty
                            : e.Location.State,
                        PhotoPath = e.Photopath
                    })
                    .ToListAsync();

                ViewBag.Departments = await _context.Departments
                    .AsNoTracking()
                    .OrderBy(d => d.DepartmentName)
                    .Select(d => new SelectListItem
                    {
                        Value = d.DepartmentId.ToString(),
                        Text = d.DepartmentName,
                        Selected = d.DepartmentId == departmentId
                    })
                    .ToListAsync();

                return View(new EmployeeIndexViewModel
                {
                    Employees = employees,
                    SearchTerm = searchTerm ?? string.Empty,
                    DepartmentId = departmentId,
                    Page = currentPage,
                    PageSize = pageSize,
                    TotalPages = totalPages,
                    TotalCount = totalCount
                });
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while loading employee listing.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        // GET: Employee/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            try
            {
                await LoadDepartments();
                return View(new EmployeeCreateViewModel());
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while loading employee registration.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id is null or <= 0)
            {
                return NotFound();
            }

            try
            {
                var employee = await _context.Employees
                    .AsNoTracking()
                    .Include(item => item.Department)
                    .Include(item => item.Location)
                    .Include(item => item.EmployeeExperiences)
                    .SingleOrDefaultAsync(item => item.EmployeeId == id.Value);

                if (employee is null)
                {
                    return NotFound();
                }

                var model = new EmployeeEditViewModel
                {
                    EmployeeId = employee.EmployeeId,
                    EmployeeName = employee.EmployeeName,
                    Email = employee.Email,
                    DepartmentId = employee.DepartmentId,
                    LocationId = employee.LocationId,
                    Pincode = employee.Location?.Pincode ?? string.Empty,
                    State = employee.Location?.State ?? string.Empty,
                    Country = employee.Location?.Country ?? string.Empty,
                    ExistingPhotoPath = employee.Photopath,
                    Experiences = employee.EmployeeExperiences?
                        .OrderBy(experience => experience.ExperienceId)
                        .Select(experience => new EmployeeExperienceViewModel
                        {
                            ExperienceId = experience.ExperienceId,
                            CompanyName = experience.CompanyName,
                            Designation = experience.Designation,
                            JobDescription = experience.JobDescription,
                            StartDate = experience.StartDate,
                            EndDate = experience.EndDate
                        })
                        .ToList() ?? new List<EmployeeExperienceViewModel>()
                };

                var matchingLocations = await _context.Locations
                    .AsNoTracking()
                    .Where(location => location.Pincode == model.Pincode)
                    .OrderBy(location => location.City)
                    .ToListAsync();
                SetEditLocationOptions(model, matchingLocations, employee.Location);
                await LoadDepartments();

                return View(model);
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while loading employee {EmployeeId} for editing.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EmployeeEditViewModel model)
        {
            if (id <= 0)
            {
                return NotFound();
            }

            model.EmployeeId = id;
            ModelState.Remove(nameof(model.EmployeeId));

            Employee? employee = null;
            List<Location> matchingLocations = new();
            Location? selectedLocation = null;
            string? newPhotoPath = null;
            string? newPhotoFullPath = null;

            try
            {
                employee = await _context.Employees
                    .Include(item => item.Department)
                    .Include(item => item.Location)
                    .Include(item => item.EmployeeExperiences)
                    .SingleOrDefaultAsync(item => item.EmployeeId == id);

                if (employee is null)
                {
                    return NotFound();
                }

                model.ExistingPhotoPath = employee.Photopath;
                ModelState.Remove(nameof(model.ExistingPhotoPath));
                ValidateExperiences(model.Experiences);

                if (IsValidPincode(model.Pincode))
                {
                    try
                    {
                        matchingLocations = await _context.Locations
                            .AsNoTracking()
                            .Where(location => location.Pincode == model.Pincode)
                            .OrderBy(location => location.City)
                            .ToListAsync();
                    }
                    catch (DbException exception)
                    {
                        _logger.LogError(exception, "Database read failed while validating the location for employee registration.");
                        return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
                    }

                    if (matchingLocations.Count == 0)
                    {
                        ModelState.AddModelError(
                            nameof(model.Pincode),
                            "No cities or localities were found for this pincode.");
                    }
                    else if (model.LocationId.HasValue)
                    {
                        selectedLocation = matchingLocations
                            .FirstOrDefault(location => location.LocationId == model.LocationId.Value);

                        if (selectedLocation is null)
                        {
                            ModelState.Remove(nameof(model.LocationId));
                            model.LocationId = null;
                            ModelState.AddModelError(
                                nameof(model.LocationId),
                                "The selected city or locality does not match this pincode.");
                        }
                    }
                }
                else
                {
                    ModelState.Remove(nameof(model.LocationId));
                    model.LocationId = null;
                }

                SetEditLocationOptions(model, matchingLocations, selectedLocation);

                if (!await _context.Departments
                        .AnyAsync(department => department.DepartmentId == model.DepartmentId))
                {
                    ModelState.AddModelError(
                        nameof(model.DepartmentId),
                        "Select a valid department.");
                }

                var email = model.Email?.Trim() ?? string.Empty;
                if (await _context.Employees.AnyAsync(item =>
                        item.EmployeeId != id && item.Email == email))
                {
                    ModelState.AddModelError(
                        nameof(model.Email),
                        "This email address is already registered.");
                }

                var existingExperiences = employee.EmployeeExperiences?.ToDictionary(
                    experience => experience.ExperienceId) ?? new Dictionary<int, EmployeeExperience>();
                var submittedExperienceIds = model.Experiences
                    .Where(experience => experience.ExperienceId.HasValue)
                    .Select(experience => experience.ExperienceId!.Value)
                    .ToList();

                if (submittedExperienceIds.Count != submittedExperienceIds.Distinct().Count() ||
                    submittedExperienceIds.Any(experienceId => !existingExperiences.ContainsKey(experienceId)))
                {
                    ModelState.AddModelError(
                        nameof(model.Experiences),
                        "One or more experience records are invalid. Reload the page and try again.");
                }

                if (model.Photo is not null)
                {
                    var photoError = await ValidatePhotoAsync(model.Photo);
                    if (photoError is not null)
                    {
                        ModelState.AddModelError(nameof(model.Photo), photoError);
                    }
                }

                if (!ModelState.IsValid || selectedLocation is null)
                {
                    return await RenderEditViewAsync(model);
                }

                var oldPhotoPath = employee.Photopath;
                if (model.Photo is not null)
                {
                    var savedPhoto = await SavePhotoAsync(model.Photo);
                    newPhotoPath = savedPhoto.RelativePath;
                    newPhotoFullPath = savedPhoto.FullPath;
                }

                employee.EmployeeName = model.EmployeeName.Trim();
                employee.Email = email;
                employee.DepartmentId = model.DepartmentId;
                employee.LocationId = selectedLocation.LocationId;

                var experiences = employee.EmployeeExperiences ??= new List<EmployeeExperience>();
                var retainedExperienceIds = new HashSet<int>();
                foreach (var experienceModel in model.Experiences.Where(HasExperienceDetails))
                {
                    if (experienceModel.ExperienceId.HasValue)
                    {
                        var experience = existingExperiences[experienceModel.ExperienceId.Value];
                        UpdateExperience(experience, experienceModel);
                        retainedExperienceIds.Add(experience.ExperienceId);
                    }
                    else
                    {
                        experiences.Add(CreateExperience(experienceModel));
                    }
                }

                foreach (var experience in existingExperiences.Values
                             .Where(experience => !retainedExperienceIds.Contains(experience.ExperienceId)))
                {
                    _context.EmployeeExperiences.Remove(experience);
                }

                if (newPhotoPath is not null)
                {
                    employee.Photopath = newPhotoPath;
                }

                await _context.SaveChangesAsync();

                if (newPhotoPath is not null)
                {
                    newPhotoFullPath = null;
                    TryDeleteExistingPhoto(oldPhotoPath);
                }

                await DispatchNotificationSafelyAsync(
                    new EmployeeNotificationEvent(
                        "Employee Updated",
                        employee.EmployeeId,
                        employee.EmployeeName,
                        employee.Email,
                        DateTime.UtcNow));

                TempData["Success"] = "Employee updated successfully.";
                return RedirectToAction(nameof(Edit), new { id });
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Database update failed while saving employee {EmployeeId}.", id);
                TryDeleteNewPhoto(newPhotoFullPath);
                ModelState.AddModelError(string.Empty, "Unable to update employee. Please try again.");
                return await RenderEditViewAsync(model);
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database operation failed while editing employee {EmployeeId}.", id);
                TryDeleteNewPhoto(newPhotoFullPath);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
            catch (IOException exception)
            {
                _logger.LogError(exception, "Photo file operation failed while editing employee {EmployeeId}.", id);
                TryDeleteNewPhoto(newPhotoFullPath);
                ModelState.AddModelError(nameof(model.Photo), "The photo could not be saved. Please try again.");
                return await RenderEditViewAsync(model);
            }
            catch (UnauthorizedAccessException exception)
            {
                _logger.LogError(exception, "Photo access failed while editing employee {EmployeeId}.", id);
                TryDeleteNewPhoto(newPhotoFullPath);
                ModelState.AddModelError(nameof(model.Photo), "The photo could not be saved. Please try again.");
                return await RenderEditViewAsync(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Details(int? id)
        {
            if (id is null or <= 0)
            {
                return NotFound();
            }

            try
            {
                var employee = await _context.Employees
                    .AsNoTracking()
                    .Include(item => item.Department)
                    .Include(item => item.Location)
                    .Include(item => item.EmployeeExperiences)
                    .SingleOrDefaultAsync(item => item.EmployeeId == id.Value);

                return employee is null
                    ? NotFound()
                    : View(ToDetailsViewModel(employee));
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while loading employee {EmployeeId} details.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id is null or <= 0)
            {
                return NotFound();
            }

            try
            {
                var employee = await _context.Employees
                    .AsNoTracking()
                    .Include(item => item.Department)
                    .Include(item => item.Location)
                    .Include(item => item.EmployeeExperiences)
                    .SingleOrDefaultAsync(item => item.EmployeeId == id.Value);

                return employee is null
                    ? NotFound()
                    : View(ToDetailsViewModel(employee));
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while loading employee {EmployeeId} for deletion.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            if (id <= 0)
            {
                return NotFound();
            }

            try
            {
                var employee = await _context.Employees
                    .Include(item => item.EmployeeExperiences)
                    .SingleOrDefaultAsync(item => item.EmployeeId == id);

                if (employee is null)
                {
                    return NotFound();
                }

                var notificationEvent = new EmployeeNotificationEvent(
                    "Employee Deleted",
                    employee.EmployeeId,
                    employee.EmployeeName,
                    employee.Email,
                    DateTime.UtcNow);
                var photoPath = employee.Photopath;

                _context.Employees.Remove(employee);
                await _context.SaveChangesAsync();

                TryDeleteExistingPhoto(photoPath);
                await DispatchNotificationSafelyAsync(notificationEvent);
                TempData["Success"] = "Employee deleted successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Database update failed while deleting employee {EmployeeId}.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Unable to delete employee. Please try again.");
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database operation failed while deleting employee {EmployeeId}.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetLocationsByPincode(string? pincode)
        {
            if (!IsValidPincode(pincode))
            {
                return BadRequest(new { message = "Enter a valid 6-digit pincode." });
            }

            try
            {
                var locations = await _context.Locations
                    .AsNoTracking()
                    .Where(location => location.Pincode == pincode)
                    .OrderBy(location => location.City)
                    .Select(location => new
                    {
                        locationId = location.LocationId,
                        city = location.City,
                        state = location.State,
                        country = location.Country
                    })
                    .ToListAsync();

                if (locations.Count == 0)
                {
                    return NotFound(new { message = "No cities or localities were found for this pincode." });
                }

                return Ok(new { locations });
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while looking up locations for pincode {Pincode}.", pincode);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Location data is temporarily unavailable." });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Photo(int? id)
        {
            if (id is null or <= 0)
            {
                return NotFound();
            }

            try
            {
                var storedPath = await _context.Employees
                    .AsNoTracking()
                    .Where(employee => employee.EmployeeId == id.Value)
                    .Select(employee => employee.Photopath)
                    .SingleOrDefaultAsync();
                var fullPath = _photoStorage.GetFilePath(storedPath);
                if (fullPath is null || !System.IO.File.Exists(fullPath))
                {
                    return NotFound();
                }

                var contentType = Path.GetExtension(fullPath).ToLowerInvariant() switch
                {
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".png" => "image/png",
                    _ => "application/octet-stream"
                };
                return PhysicalFile(fullPath, contentType);
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while loading the photo for employee {EmployeeId}.", id);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        // POST: Employee/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            EmployeeCreateViewModel model)
        {
            ValidateExperiences(model.Experiences);

            var matchingLocations = new List<Location>();
            Location? selectedLocation = null;

            if (IsValidPincode(model.Pincode))
            {
                matchingLocations = await _context.Locations
                    .AsNoTracking()
                    .Where(location => location.Pincode == model.Pincode)
                    .OrderBy(location => location.City)
                    .ToListAsync();

                if (matchingLocations.Count == 0)
                {
                    ModelState.AddModelError(
                        nameof(model.Pincode),
                        "No cities or localities were found for this pincode.");
                }
                else if (model.LocationId.HasValue)
                {
                    selectedLocation = matchingLocations
                        .FirstOrDefault(location => location.LocationId == model.LocationId.Value);

                    if (selectedLocation is null)
                    {
                        ModelState.Remove(nameof(model.LocationId));
                        model.LocationId = null;
                        ModelState.AddModelError(
                            nameof(model.LocationId),
                            "The selected city or locality does not match this pincode.");
                    }
                }
            }
            else
            {
                ModelState.Remove(nameof(model.LocationId));
                model.LocationId = null;
            }

            model.Cities = matchingLocations
                .Select(location => new SelectListItem
                {
                    Value = location.LocationId.ToString(),
                    Text = location.City,
                    Selected = location.LocationId == model.LocationId
                })
                .ToList();
            model.State = selectedLocation?.State ?? string.Empty;
            model.Country = selectedLocation?.Country ?? string.Empty;
            ModelState.Remove(nameof(model.State));
            ModelState.Remove(nameof(model.Country));

            if (!ModelState.IsValid || selectedLocation is null)
            {
                return await RenderCreateViewAsync(model);
            }

            var email = model.Email?.Trim() ?? string.Empty;
            bool emailExists;
            try
            {
                emailExists = await _context.Employees
                    .AnyAsync(e => e.Email == email);
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while checking registration email.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }

            if (emailExists)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "This email address is already registered.");

                return await RenderCreateViewAsync(model);
            }

            string? photoError = null;
            if (model.Photo != null)
            {
                photoError = await ValidatePhotoAsync(model.Photo);
            }

            if (photoError is not null)
            {
                ModelState.AddModelError(nameof(model.Photo), photoError);
                return await RenderCreateViewAsync(model);
            }

            StoredEmployeePhoto? savedPhoto = null;
            var employeeSaved = false;
            try
            {
                if (model.Photo is not null)
                {
                    savedPhoto = await SavePhotoAsync(model.Photo);
                }

                var employee = new Employee
                {
                    EmployeeName = model.EmployeeName.Trim(),
                    Email = email,
                    DepartmentId = model.DepartmentId,
                    LocationId = selectedLocation.LocationId,
                    Photopath = savedPhoto?.RelativePath,
                    EmployeeExperiences = model.Experiences
                        .Where(HasExperienceDetails)
                        .Select(experience => new EmployeeExperience
                        {
                            CompanyName = experience.CompanyName!.Trim(),
                            Designation = experience.Designation!.Trim(),
                            JobDescription = experience.JobDescription?.Trim() ?? string.Empty,
                            StartDate = experience.StartDate!.Value,
                            EndDate = experience.EndDate
                        })
                        .ToList()
                };

                _context.Employees.Add(employee);

                await _context.SaveChangesAsync();
                employeeSaved = true;

                await DispatchNotificationSafelyAsync(
                    new EmployeeNotificationEvent(
                        "Employee Created",
                        employee.EmployeeId,
                        employee.EmployeeName,
                        employee.Email,
                        DateTime.UtcNow));

                TempData["Success"] = "Employee registered successfully.";
                return RedirectToAction(nameof(Create));
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Database update failed while registering employee.");
                ModelState.AddModelError(string.Empty, "Unable to register employee. Please try again.");
                return await RenderCreateViewAsync(model);
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database operation failed while registering employee.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
            catch (IOException exception)
            {
                _logger.LogError(exception, "Photo file operation failed while registering employee.");
                ModelState.AddModelError(nameof(model.Photo), "The photo could not be saved. Please try again.");
                return await RenderCreateViewAsync(model);
            }
            catch (UnauthorizedAccessException exception)
            {
                _logger.LogError(exception, "Photo access failed while registering employee.");
                ModelState.AddModelError(nameof(model.Photo), "The photo could not be saved. Please try again.");
                return await RenderCreateViewAsync(model);
            }
            finally
            {
                if (!employeeSaved && savedPhoto is not null)
                {
                    TryDeleteNewPhoto(savedPhoto.FullPath);
                }
            }
        }

        private void ValidateExperiences(IReadOnlyList<EmployeeExperienceViewModel> experiences)
        {
            for (var index = 0; index < experiences.Count; index++)
            {
                var experience = experiences[index];
                if (!HasExperienceDetails(experience))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(experience.CompanyName))
                {
                    ModelState.AddModelError(
                        $"Experiences[{index}].CompanyName",
                        "Company name is required.");
                }

                if (string.IsNullOrWhiteSpace(experience.Designation))
                {
                    ModelState.AddModelError(
                        $"Experiences[{index}].Designation",
                        "Designation is required.");
                }

                if (!experience.StartDate.HasValue)
                {
                    ModelState.AddModelError(
                        $"Experiences[{index}].StartDate",
                        "Start date is required.");
                }
                else if (experience.EndDate.HasValue &&
                         experience.EndDate.Value < experience.StartDate.Value)
                {
                    ModelState.AddModelError(
                        $"Experiences[{index}].EndDate",
                        "Experience end date cannot be earlier than start date.");
                }
            }
        }

        private static bool HasExperienceDetails(EmployeeExperienceViewModel experience)
        {
            return !string.IsNullOrWhiteSpace(experience.CompanyName) ||
                   !string.IsNullOrWhiteSpace(experience.Designation) ||
                   !string.IsNullOrWhiteSpace(experience.JobDescription) ||
                   experience.StartDate.HasValue ||
                   experience.EndDate.HasValue;
        }

        private static EmployeeExperience CreateExperience(EmployeeExperienceViewModel model)
        {
            var experience = new EmployeeExperience();
            UpdateExperience(experience, model);
            return experience;
        }

        private static EmployeeDetailsViewModel ToDetailsViewModel(Employee employee)
        {
            return new EmployeeDetailsViewModel
            {
                EmployeeId = employee.EmployeeId,
                EmployeeName = employee.EmployeeName,
                Email = employee.Email,
                DepartmentName = employee.Department?.DepartmentName ?? string.Empty,
                Pincode = employee.Location?.Pincode ?? string.Empty,
                City = employee.Location?.City ?? string.Empty,
                State = employee.Location?.State ?? string.Empty,
                Country = employee.Location?.Country ?? string.Empty,
                PhotoPath = employee.Photopath,
                Experiences = employee.EmployeeExperiences?
                    .OrderBy(experience => experience.StartDate)
                    .Select(experience => new EmployeeExperienceViewModel
                    {
                        ExperienceId = experience.ExperienceId,
                        CompanyName = experience.CompanyName,
                        Designation = experience.Designation,
                        JobDescription = experience.JobDescription,
                        StartDate = experience.StartDate,
                        EndDate = experience.EndDate
                    })
                    .ToList() ?? new List<EmployeeExperienceViewModel>()
            };
        }

        private static void UpdateExperience(
            EmployeeExperience experience,
            EmployeeExperienceViewModel model)
        {
            experience.CompanyName = model.CompanyName!.Trim();
            experience.Designation = model.Designation!.Trim();
            experience.JobDescription = model.JobDescription?.Trim() ?? string.Empty;
            experience.StartDate = model.StartDate!.Value;
            experience.EndDate = model.EndDate;
        }

        private void SetEditLocationOptions(
            EmployeeEditViewModel model,
            IReadOnlyCollection<Location> matchingLocations,
            Location? selectedLocation)
        {
            model.Cities = matchingLocations
                .Select(location => new SelectListItem
                {
                    Value = location.LocationId.ToString(),
                    Text = location.City,
                    Selected = location.LocationId == model.LocationId
                })
                .ToList();
            model.State = selectedLocation?.State ?? string.Empty;
            model.Country = selectedLocation?.Country ?? string.Empty;
            ModelState.Remove(nameof(model.State));
            ModelState.Remove(nameof(model.Country));
        }

        private static async Task<string?> ValidatePhotoAsync(IFormFile photo)
        {
            if (photo.Length == 0)
            {
                return "Uploaded photo is empty.";
            }

            if (photo.Length > MaxPhotoSize)
            {
                return "Photo size cannot exceed 2 MB.";
            }

            var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
            if (!AllowedPhotoExtensions.Contains(extension))
            {
                return "Only JPG, JPEG and PNG images are allowed.";
            }

            var signature = new byte[8];
            await using var stream = photo.OpenReadStream();
            var bytesRead = await stream.ReadAsync(signature.AsMemory());
            var isJpeg = (extension is ".jpg" or ".jpeg") &&
                         bytesRead >= 3 &&
                         signature[0] == 0xFF &&
                         signature[1] == 0xD8 &&
                         signature[2] == 0xFF;
            var isPng = extension == ".png" &&
                        bytesRead == signature.Length &&
                        signature.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

            return isJpeg || isPng
                ? null
                : "The uploaded file content does not match a supported image type.";
        }

        private Task<StoredEmployeePhoto> SavePhotoAsync(IFormFile photo)
        {
            return _photoStorage.SaveAsync(photo);
        }

        private void TryDeleteNewPhoto(string? fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
            {
                return;
            }

            try
            {
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(exception, "Failed to clean up newly uploaded employee photo {PhotoPath}.", fullPath);
            }
        }

        private void TryDeleteExistingPhoto(string? photoPath)
        {
            try
            {
                _photoStorage.Delete(photoPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(exception, "Employee was updated, but old photo cleanup failed for {PhotoPath}.", photoPath);
                TempData["Warning"] = "Employee was updated, but the old photo could not be removed.";
            }
        }

        private static bool IsValidPincode(string? pincode)
        {
            return pincode is { Length: 6 } &&
                   pincode.All(character => character >= '0' && character <= '9');
        }

        // Load department dropdown
        private async Task LoadDepartments()
        {
            ViewBag.Departments = await _context.Departments
                .OrderBy(d => d.DepartmentName)
                .Select(d => new SelectListItem
                {
                    Value = d.DepartmentId.ToString(),
                    Text = d.DepartmentName
                })
                .ToListAsync();
        }

        private async Task<IActionResult> RenderEditViewAsync(EmployeeEditViewModel model)
        {
            try
            {
                await LoadDepartments();
                return View("Edit", model);
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while redisplaying employee {EmployeeId} edit form.", model.EmployeeId);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        private async Task<IActionResult> RenderCreateViewAsync(EmployeeCreateViewModel model)
        {
            try
            {
                await LoadDepartments();
                return View("Create", model);
            }
            catch (DbException exception)
            {
                _logger.LogError(exception, "Database read failed while redisplaying employee registration.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "Employee data is temporarily unavailable.");
            }
        }

        private async Task DispatchNotificationSafelyAsync(EmployeeNotificationEvent notificationEvent)
        {
            try
            {
                await _notificationDispatcher.DispatchAsync(notificationEvent);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Notification dispatch failed for employee event {EventType}; employee changes remain saved.",
                    notificationEvent.EventType);
            }
        }

    }
}
