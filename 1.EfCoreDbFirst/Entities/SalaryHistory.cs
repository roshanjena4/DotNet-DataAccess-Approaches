using System;
using System.Collections.Generic;

namespace EfCoreDbFirst.Api.Entities;

public partial class SalaryHistory
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }

    public decimal OldSalary { get; set; }

    public decimal NewSalary { get; set; }

    public string ChangedBy { get; set; } = null!;

    public DateTime ChangedAt { get; set; }

    public virtual Employee Employee { get; set; } = null!;
}
