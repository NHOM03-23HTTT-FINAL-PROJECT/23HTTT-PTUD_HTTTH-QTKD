using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;
using Xunit;

namespace QTKD.UnitTests.Identity;

public sealed class UserRoleTests
{
    [Fact]
    public void Accounting_department_roles_follow_the_database_enum()
    {
        var names = Enum.GetNames<UserRole>();

        Assert.Contains("Accountant", names);
        Assert.Contains("AccountingManager", names);
        Assert.DoesNotContain("AccountantManager", names);
    }

    [Fact]
    public void Every_role_has_a_code()
    {
        Assert.All(Enum.GetValues<UserRole>(), role => Assert.True(IdentityCodes.RoleCodes.ContainsKey(role), role.ToString()));
    }
}
