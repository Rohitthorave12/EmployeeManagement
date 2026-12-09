using Microsoft.EntityFrameworkCore;
using EmployeeManagement.Web.Models;

namespace EmployeeManagement.Web.Data
{
    public class ApplicationDbContext : DbContext
    {
       public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<Employee> Employees { get; set; }
        public DbSet<Department> Departments { get; set; } 
        public DbSet<Location> Locations { get; set; }
        public DbSet<EmployeeExperience> EmployeeExperiences { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            //Department-Employee (one to many)
            modelBuilder.Entity<Employee>()
                .HasOne(d => d.Department)
                .WithMany(e => e.Employees)
                .HasForeignKey(e => e.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            //Employee - EmployeeExperience (one to many)
            modelBuilder.Entity<EmployeeExperience>()
                .HasKey(e => e.ExperienceId);
            modelBuilder.Entity<EmployeeExperience>()
                .HasOne(e => e.Employee)
                .WithMany(e=> e.EmployeeExperiences)
                .HasForeignKey(e => e.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);
            //Location-Employee (one to many)
            modelBuilder.Entity<Employee>()
                .HasOne(l => l.Location)
                .WithMany()
                .HasForeignKey(e => e.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.Email)
                .IsUnique();
            modelBuilder.Entity<Notification>()
                .HasIndex(notification => new
                {
                    notification.IsRead,
                    notification.CreatedAtUtc
                });
        }
    }
}