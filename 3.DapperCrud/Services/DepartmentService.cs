using DapperCrud.Api.Common;
using DapperCrud.Api.Dtos;
using DapperCrud.Api.Repositories;

namespace DapperCrud.Api.Services;

public sealed class DepartmentService(IDepartmentRepository departments) : IDepartmentService
{
    public Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct) => departments.GetAllAsync(ct);

    public async Task<DepartmentDetailDto> GetAsync(int id, CancellationToken ct) =>
        await departments.GetWithEmployeesAsync(id, ct) ?? throw NotFound(id);

    public async Task<DepartmentDto> CreateAsync(SaveDepartmentRequest request, CancellationToken ct)
    {
        string name = request.Name.Trim(), location = request.Location.Trim();
        var id = await departments.CreateAsync(name, location, ct); // duplicate name -> 409 in GlobalExceptionHandler
        return new DepartmentDto { Id = id, Name = name, Location = location };
    }

    public async Task UpdateAsync(int id, SaveDepartmentRequest request, CancellationToken ct)
    {
        if (!await departments.UpdateAsync(id, request.Name.Trim(), request.Location.Trim(), ct)) throw NotFound(id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        if (await departments.HasEmployeesAsync(id, ct))
            throw new ConflictException("This department has current or former employees and cannot be deleted.");
        if (!await departments.DeleteAsync(id, ct)) throw NotFound(id);
    }

    public async Task<SalaryRaiseResult> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct)
    {
        if (decimal.Round(percent, 2) != percent)
            throw new BusinessRuleException("Percent can have at most 2 decimal places.");
        if (!await departments.ExistsAsync(id, ct)) throw NotFound(id);
        return new SalaryRaiseResult(await departments.RaiseSalariesAsync(id, percent, changedBy, ct));
    }

    private static NotFoundException NotFound(int id) => new($"Department {id} was not found.");
}
