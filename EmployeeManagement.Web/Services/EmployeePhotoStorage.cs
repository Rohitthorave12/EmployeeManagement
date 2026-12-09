namespace EmployeeManagement.Web.Services
{
    public sealed class EmployeePhotoStorage
    {
        private const string StoredPathPrefix = "/uploads/employees/";
        private readonly string _privateDirectory;
        private readonly string _legacyDirectory;

        public EmployeePhotoStorage(
            IWebHostEnvironment environment,
            IConfiguration configuration)
        {
            var webRoot = Path.GetFullPath(
                environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"));
            var configuredPath = configuration["EmployeePhotos:StoragePath"];
            var storagePath = string.IsNullOrWhiteSpace(configuredPath)
                ? Path.Combine(environment.ContentRootPath, "App_Data", "employee-photos")
                : Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.Combine(environment.ContentRootPath, configuredPath);

            _privateDirectory = Path.GetFullPath(storagePath);
            var relativePath = Path.GetRelativePath(webRoot, _privateDirectory);
            var isInsideWebRoot = relativePath == "." ||
                                  (relativePath != ".." &&
                                   !relativePath.StartsWith(
                                       $"..{Path.DirectorySeparatorChar}",
                                       StringComparison.Ordinal) &&
                                   !Path.IsPathRooted(relativePath));
            if (isInsideWebRoot)
            {
                throw new InvalidOperationException(
                    "Employee photo storage must be outside the web root.");
            }

            _legacyDirectory = Path.Combine(webRoot, "uploads", "employees");
        }

        public async Task<StoredEmployeePhoto> SaveAsync(IFormFile photo)
        {
            Directory.CreateDirectory(_privateDirectory);

            var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid()}{extension}";
            var fullPath = Path.Combine(_privateDirectory, fileName);
            var copyCompleted = false;

            try
            {
                await using var stream = new FileStream(
                    fullPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None);
                await photo.CopyToAsync(stream);
                copyCompleted = true;
            }
            finally
            {
                if (!copyCompleted && File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }

            return new StoredEmployeePhoto($"{StoredPathPrefix}{fileName}", fullPath);
        }

        public void MoveLegacyFilesToPrivateStorage()
        {
            if (!Directory.Exists(_legacyDirectory))
            {
                return;
            }

            Directory.CreateDirectory(_privateDirectory);
            foreach (var legacyPath in Directory.EnumerateFiles(
                         _legacyDirectory,
                         "*",
                         SearchOption.TopDirectoryOnly))
            {
                if ((File.GetAttributes(legacyPath) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("Employee photo storage contains an unexpected linked file.");
                }

                var fileName = Path.GetFileName(legacyPath);
                var privatePath = Path.Combine(_privateDirectory, fileName);
                if (File.Exists(privatePath))
                {
                    throw new IOException(
                        $"Cannot safely migrate employee photo '{fileName}' because a private copy already exists.");
                }

                File.Move(legacyPath, privatePath);
            }
        }

        public string? GetFilePath(string? storedPhotoPath)
        {
            if (string.IsNullOrWhiteSpace(storedPhotoPath) ||
                !storedPhotoPath.StartsWith(StoredPathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var fileName = storedPhotoPath[StoredPathPrefix.Length..];
            if (string.IsNullOrWhiteSpace(fileName) ||
                fileName is "." or ".." ||
                !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
            {
                return null;
            }

            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            if (extension is not (".jpg" or ".jpeg" or ".png"))
            {
                return null;
            }

            return Path.Combine(_privateDirectory, fileName);
        }

        public void Delete(string? storedPhotoPath)
        {
            var privatePath = GetFilePath(storedPhotoPath);
            if (privatePath is null)
            {
                return;
            }

            if (File.Exists(privatePath))
            {
                File.Delete(privatePath);
            }

            var fileName = Path.GetFileName(privatePath);
            var legacyPath = Path.Combine(_legacyDirectory, fileName);
            if (File.Exists(legacyPath))
            {
                File.Delete(legacyPath);
            }
        }
    }

    public sealed record StoredEmployeePhoto(string RelativePath, string FullPath);
}
