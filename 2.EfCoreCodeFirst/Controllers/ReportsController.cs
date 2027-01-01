using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Services;

namespace EfCoreCodeFirst.Api.Controllers;

/// <summary>The classic SQL reporting queries, exposed as endpoints.</summary>
[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController(IReportService reports) : ControllerBase
{
    [HttpGet("nth-highest-salary")]
    public Task<IReadOnlyList<RankedEmployeeDto>> NthHighest([FromQuery, Range(1, 1000)] int n = 2, CancellationToken ct = default) =>
        reports.GetNthHighestSalaryAsync(n, ct);

    [HttpGet("top-earners")]
    public Task<IReadOnlyList<RankedEmployeeDto>> TopEarners([FromQuery, Range(1, 100)] int perDepartment = 1, CancellationToken ct = default) =>
        reports.GetTopEarnersPerDepartmentAsync(perDepartment, ct);

    [HttpGet("department-summary")]
    public Task<IReadOnlyList<DepartmentSummaryDto>> DepartmentSummary(CancellationToken ct) =>
        reports.GetDepartmentSummaryAsync(ct);
}
