using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EfCoreCodeFirst.Api.Auth;
using EfCoreCodeFirst.Api.Common;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Services;

namespace EfCoreCodeFirst.Api.Controllers;

[ApiController] // automatic 400 for invalid models + binding source inference
[Route("api/employees")]
[Authorize]     // any logged-in user can read; only Admin can write
public class EmployeesController(IEmployeeService employees) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<EmployeeDto>> Search([FromQuery] EmployeeQuery query, CancellationToken ct) =>
        employees.SearchAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<EmployeeDto> Get(int id, CancellationToken ct) => employees.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<EmployeeDto>> Create(CreateEmployeeRequest request, CancellationToken ct)
    {
        var created = await employees.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created); // 201 + Location header
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<EmployeeDto> Update(int id, UpdateEmployeeRequest request, CancellationToken ct) =>
        employees.UpdateAsync(id, request, ct);

    [HttpPatch("{id:int}/salary")]
    [Authorize(Roles = Roles.Admin)]
    public Task<EmployeeDto> ChangeSalary(int id, ChangeSalaryRequest request, CancellationToken ct) =>
        employees.ChangeSalaryAsync(id, request, User.Identity!.Name!, ct);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await employees.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/salary-history")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IReadOnlyList<SalaryHistoryDto>> SalaryHistory(int id, CancellationToken ct) =>
        employees.GetSalaryHistoryAsync(id, ct);
}
