using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;

namespace QTKD.Api.Controllers.Identity;

[ApiController]
[IdentityValidation]
[Route("api/v1/departments")]
public sealed class DepartmentsController(IIdentityService identity) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public Task<IReadOnlyList<Department>> List(CancellationToken ct) => identity.Departments(ct);

    [HttpPost]
    [Authorize(Policy = "departments.manage")]
    [RequireCsrf]
    public Task<Department> Create(DepartmentRequest request, CancellationToken ct) =>
        identity.SaveDepartment(null, request, ct);

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "departments.manage")]
    [RequireCsrf]
    public Task<Department> Update(Guid id, DepartmentRequest request, CancellationToken ct) =>
        identity.SaveDepartment(id, request, ct);
}
