using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EfCoreCodeFirst.Api.Auth;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Services;

namespace EfCoreCodeFirst.Api.Controllers;

[ApiController]
[Route("api/departments")]
[Authorize]
public class DepartmentsController(IDepartmentService departments) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<DepartmentDto>> GetAll(CancellationToken ct) => departments.GetAllAsync(ct);

    [HttpGet("{id:int}")]
    public Task<DepartmentDetailDto> Get(int id, CancellationToken ct) => departments.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DepartmentDto>> Create(SaveDepartmentRequest request, CancellationToken ct)
    {
        var created = await departments.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(int id, SaveDepartmentRequest request, CancellationToken ct)
    {
        await departments.UpdateAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await departments.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Raises every salary in the department by a percentage, in one transaction.</summary>
    [HttpPost("{id:int}/salary-raise")]
    [Authorize(Roles = Roles.Admin)]
    public Task<SalaryRaiseResult> RaiseSalaries(int id, SalaryRaiseRequest request, CancellationToken ct) =>
        departments.RaiseSalariesAsync(id, request.Percent, User.Identity!.Name!, ct);
}
