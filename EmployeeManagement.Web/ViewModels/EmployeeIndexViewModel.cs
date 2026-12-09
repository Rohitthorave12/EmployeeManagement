namespace EmployeeManagement.Web.ViewModels
{
    public class EmployeeIndexViewModel
    {
        public IReadOnlyList<EmployeeListViewModel> Employees { get; set; } =
            Array.Empty<EmployeeListViewModel>();
        public string SearchTerm { get; set; } = string.Empty;
        public int? DepartmentId { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; } = 10;
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
    }
}
