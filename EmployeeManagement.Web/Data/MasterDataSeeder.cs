using EmployeeManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Web.Data
{
    public static class MasterDataSeeder
    {
        private static readonly string[] DepartmentNames =
        {
            "IT",
            "HR",
            "Finance",
            "Operations",
            "Administration"
        };

        private static readonly (string Pincode, string City, string State, string Country)[] LocationData =
        {
            ("110001", "Bengali Market", "Delhi", "India"),
            ("110001", "Connaught Place", "Delhi", "India"),
            ("400001", "Bazargate", "Maharashtra", "India"),
            ("400001", "Town Hall (Mumbai)", "Maharashtra", "India"),
            ("560001", "Bangalore Bazaar", "Karnataka", "India"),
            ("560001", "Vasanthanagar", "Karnataka", "India")
        };

        public static async Task SeedAsync(ApplicationDbContext context)
        {
            var existingDepartmentNames = (await context.Departments
                    .AsNoTracking()
                    .Select(department => department.DepartmentName)
                    .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var departmentName in DepartmentNames)
            {
                if (existingDepartmentNames.Add(departmentName))
                {
                    context.Departments.Add(new Department
                    {
                        DepartmentName = departmentName
                    });
                }
            }

            var existingLocationKeys = (await context.Locations
                    .AsNoTracking()
                    .Select(location => new { location.Pincode, location.City })
                    .ToListAsync())
                .Select(location => GetLocationKey(location.Pincode, location.City))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var location in LocationData)
            {
                if (!existingLocationKeys.Add(GetLocationKey(location.Pincode, location.City)))
                {
                    continue;
                }

                context.Locations.Add(new Location
                {
                    Pincode = location.Pincode,
                    City = location.City,
                    State = location.State,
                    Country = location.Country
                });
            }

            if (context.ChangeTracker.HasChanges())
            {
                await context.SaveChangesAsync();
            }
        }

        private static string GetLocationKey(string pincode, string city)
        {
            return $"{pincode.Trim()}\u001F{city.Trim()}";
        }
    }
}
