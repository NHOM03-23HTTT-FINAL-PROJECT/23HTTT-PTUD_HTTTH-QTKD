using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

internal static class PaymentEligibility
{
    public static IQueryable<UserAccount> AccountingReviewers(QtkdDbContext db, Guid creatorId, Guid submitterId) =>
        from u in db.UserAccounts
        join d in db.Departments on u.DepartmentId equals d.DepartmentId
        where u.Status == UserStatus.Active
              && !u.MustChangePassword
              && d.Code == "KTOAN"
              && u.UserId != creatorId
              && u.UserId != submitterId
              && (u.Role == UserRole.Accountant || (u.Role == UserRole.AccountingManager && d.ManagerId == u.UserId))
              && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.approve")
              && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "payments.view")
        select u;
}
