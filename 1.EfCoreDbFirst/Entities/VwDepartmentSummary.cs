using System;
using System.Collections.Generic;

namespace EfCoreDbFirst.Api.Entities;

public partial class VwDepartmentSummary
{
    public int DepartmentId { get; set; }

    public string DepartmentName { get; set; } = null!;

    public int? EmployeeCount { get; set; }

    public decimal? TotalSalary { get; set; }

    public decimal? AverageSalary { get; set; }

    public decimal? HighestSalary { get; set; }
}
