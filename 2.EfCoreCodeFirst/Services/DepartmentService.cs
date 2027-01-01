using EfCoreCodeFirst.Api.Common;
using EfCoreCodeFirst.Api.Dtos;
using EfCoreCodeFirst.Api.Entities;
using EfCoreCodeFirst.Api.Repositories;

namespace EfCoreCodeFirst.Api.Services;

public sealed class DepartmentService(IUnitOfWork uow) : IDepartmentService
{
    public Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct) => uow.Departments.GetAllAsync(ct);

    public async Task<DepartmentDetailDto> GetAsync(int id, CancellationToken ct) =>
        await uow.Departments.GetWithEmployeesAsync(id, ct) ?? throw NotFound(id);

    public async Task<DepartmentDto> CreateAsync(SaveDepartmentRequest request, CancellationToken ct)
    {
        var department = new Department { Name = request.Name.Trim(), Location = request.Location.Trim() };
        uow.Departments.Add(department);
        await uow.SaveChangesAsync(ct); // duplicate name -> UNIQUE violation -> 409 in GlobalExceptionHandler
        return new DepartmentDto { Id = department.Id, Name = department.Name, Location = department.Location };
    }

    public async Task UpdateAsync(int id, SaveDepartmentRequest request, CancellationToken ct)
    {
        var department = await uow.Departments.FindAsync(id, ct) ?? throw NotFound(id);
        department.Name = request.Name.Trim();
        department.Location = request.Location.Trim();
        await uow.SaveChangesAsync(ct); // updates only the columns that really changed
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var department = await uow.Departments.FindAsync(id, ct) ?? throw NotFound(id);
        if (await uow.Departments.HasEmployeesAsync(id, ct))
            throw new ConflictException("This department has current or former employees and cannot be deleted.");
        uow.Departments.Remove(department);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<SalaryRaiseResult> RaiseSalariesAsync(int id, decimal percent, string changedBy, CancellationToken ct)
    {
        if (decimal.Round(percent, 2) != percent)
            throw new BusinessRuleException("Percent can have at most 2 decimal places.");
        if (!await uow.Departments.ExistsAsync(d => d.Id == id, ct)) throw NotFound(id);

        var updated = await uow.ExecuteInTransactionAsync(
            () => uow.Departments.RaiseSalariesAsync(id, percent, changedBy, ct), ct);
        return new SalaryRaiseResult(updated);
    }

    private static NotFoundException NotFound(int id) => new($"Department {id} was not found.");
}
