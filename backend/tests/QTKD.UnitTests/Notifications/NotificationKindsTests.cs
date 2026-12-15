using QTKD.Domain.Notifications;
using Xunit;

namespace QTKD.UnitTests.Notifications;

// Kind is not stored: it is read back from content, so templates and parser must stay in step.
public sealed class NotificationKindsTests
{
    [Fact]
    public void Templates_keep_the_exact_wording_already_stored_in_the_database()
    {
        Assert.Equal("Bạn được phân công rà soát hồ sơ HĐ A.", NotificationKinds.Assigned("rà soát", "HĐ A"));
        Assert.Equal("Bạn không còn được phân công rà soát hồ sơ HĐ A.", NotificationKinds.Revoked("rà soát", "HĐ A"));
        Assert.Equal("Hồ sơ HĐ A: approved. Đồng ý", NotificationKinds.Decision("HĐ A", "approved", "Đồng ý"));
        Assert.Equal("Hồ sơ HĐ A: under-review. ", NotificationKinds.Decision("HĐ A", "under-review", null));
    }

    public static TheoryData<string, string> Templates => new()
    {
        { NotificationKinds.Assigned("rà soát Pháp chế", "HĐ A"), NotificationKinds.ReviewAssigned },
        { NotificationKinds.AssignmentRequired("Rà soát pháp lý", "HĐ A"), NotificationKinds.ReviewAssignmentRequired },
        { NotificationKinds.Revoked("rà soát Pháp chế", "HĐ A"), NotificationKinds.AssignmentRevoked },
        { NotificationKinds.Decision("HĐ A", "under-review", null), NotificationKinds.ReviewRequired },
        { NotificationKinds.Decision("HĐ A", "approved", "Đồng ý"), NotificationKinds.ApprovalResult },
        { NotificationKinds.Decision("HĐ A", "rejected", "Sai giá"), NotificationKinds.ApprovalResult },
        { NotificationKinds.Decision("HĐ A", "revision-requested", "Sửa điều 3"), NotificationKinds.RevisionRequested },
        { NotificationKinds.SigningAssignedMessage("HD-000001", "HĐ A"), NotificationKinds.SigningAssigned },
        { NotificationKinds.SigningReadyMessage("PL-000001", "Phụ lục A"), NotificationKinds.SigningReady },
        { NotificationKinds.SigningDeclinedMessage("HD-000001", "HĐ A", "Sai giá"), NotificationKinds.SigningDeclined },
        { NotificationKinds.SigningInvitedMessage("HD-000001", "HĐ A"), NotificationKinds.SigningInvited },
        { NotificationKinds.SigningCompletedMessage("PL-000001", "Phụ lục A", true), NotificationKinds.SigningCompleted },
        { NotificationKinds.PriceListOfficialMessage("BG-000001", 2, "HD-000001", new(2026, 1, 1), new(2026, 12, 31)), NotificationKinds.PriceListOfficial },
        { NotificationKinds.CancellationSubmitted("HD-000001", "Khách hàng đề nghị"), NotificationKinds.CancellationRequest },
        { NotificationKinds.CancellationForwarded("PL-000001"), NotificationKinds.CancellationRequest },
        { NotificationKinds.CancellationDecided("HD-000001", false, "Cần xác minh"), NotificationKinds.CancellationRequest },
        { "Đề nghị hủy HD-000001: Khách hàng đề nghị", NotificationKinds.CancellationRequest },
    };

    [Theory]
    [MemberData(nameof(Templates))]
    public void Each_template_reads_back_as_its_kind(string content, string kind) => Assert.Equal(kind, NotificationKinds.Of(content));

    public static TheoryData<string, string> Misleading => new()
    {
        // Title or comment containing another template's wording must not change the kind.
        { NotificationKinds.Assigned("rà soát", "HĐ: approved. A"), NotificationKinds.ReviewAssigned },
        { NotificationKinds.Decision("HĐ A", "rejected", "Sai giá: approved. x"), NotificationKinds.ApprovalResult },
        { NotificationKinds.Decision("HĐ A", "under-review", "Bạn được phân công lại"), NotificationKinds.ReviewRequired },
        { NotificationKinds.Decision("HĐ A\nB", "revision-requested", null), NotificationKinds.RevisionRequested },
        { NotificationKinds.SigningAssignedMessage("HD-000001", "Hồ sơ sẵn sàng để bạn ký: HĐ A: approved. "), NotificationKinds.SigningAssigned },
        { NotificationKinds.SigningReadyMessage("PL-000001", "Bạn được chọn ký hồ sơ HĐ A"), NotificationKinds.SigningReady },
    };

    [Theory]
    [MemberData(nameof(Misleading))]
    public void Title_or_comment_text_does_not_change_the_kind(string content, string kind) => Assert.Equal(kind, NotificationKinds.Of(content));

    [Theory]
    [InlineData("Hợp đồng Demo chờ rà soát; dữ liệu thử nghiệm.")]
    [InlineData("")]
    [InlineData("Hồ sơ HĐ A: draft. ")]
    [InlineData("hồ sơ HĐ A: approved. ")]
    [InlineData("Hồ sơ HĐ A: approved.")]
    public void Unknown_content_is_general(string content) => Assert.Equal(NotificationKinds.General, NotificationKinds.Of(content));

    [Theory]
    [InlineData("rejected", "không thích", "Hồ sơ \"Hợp đồng dịch vụ logistics\" đã bị từ chối. Lý do: không thích")]
    [InlineData("approved", null, "Hồ sơ \"Hợp đồng dịch vụ logistics\" đã được phê duyệt.")]
    [InlineData("revision-requested", "  ", "Hồ sơ \"Hợp đồng dịch vụ logistics\" đã bị yêu cầu chỉnh sửa.")]
    [InlineData("under-review", "Ổn", "Hồ sơ \"Hợp đồng dịch vụ logistics\" đang chờ rà soát. Lý do: Ổn")]
    [InlineData("cancelled", null, "Hồ sơ \"Hợp đồng dịch vụ logistics\" đã bị hủy.")]
    [InlineData("on-hold", "x", "Hồ sơ \"Hợp đồng dịch vụ logistics\" đã được cập nhật trạng thái. Lý do: x")]
    public void Decision_displays_in_vietnamese(string status, string? comment, string expected) =>
        Assert.Equal(expected, NotificationKinds.Display(NotificationKinds.Decision("Hợp đồng dịch vụ logistics", status, comment)));

    [Fact]
    public void Every_contract_status_has_a_phrase()
    {
        foreach (var status in Enum.GetNames<QTKD.Domain.Enums.ContractStatus>())
        {
            var kebab = string.Concat(status.Select((c, i) => i > 0 && char.IsUpper(c) ? "-" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
            Assert.DoesNotContain("cập nhật trạng thái", NotificationKinds.Display(NotificationKinds.Decision("HĐ A", kebab, null)));
        }
    }

    [Theory]
    [InlineData("Bảng giá BG-000001: Approved. Đồng ý", "Bảng giá \"BG-000001\" đã được phê duyệt. Lý do: Đồng ý")]
    [InlineData("Bảng giá BG-000001: RevisionRequested. ", "Bảng giá \"BG-000001\" đã bị yêu cầu chỉnh sửa.")]
    [InlineData("Bảng giá BG-000001: Rejected. Sai giá", "Bảng giá \"BG-000001\" đã bị từ chối. Lý do: Sai giá")]
    public void Price_list_decision_displays_in_vietnamese(string content, string expected) =>
        Assert.Equal(expected, NotificationKinds.Display(content));

    [Fact]
    public void Every_price_list_status_has_a_phrase()
    {
        foreach (var status in Enum.GetNames<QTKD.Domain.Enums.PriceListStatus>())
            Assert.DoesNotContain("cập nhật trạng thái", NotificationKinds.Display($"Bảng giá BG-1: {status}. "));
    }

    [Fact]
    public void Display_leaves_other_messages_unchanged()
    {
        var content = NotificationKinds.SigningReadyMessage("PL-000001", "Phụ lục A");
        Assert.Equal(content, NotificationKinds.Display(content));
        Assert.Equal("Hồ sơ HD-1 đã hủy. Dừng rà soát và phê duyệt.", NotificationKinds.Display("Hồ sơ HD-1 đã hủy. Dừng rà soát và phê duyệt."));
    }
}
