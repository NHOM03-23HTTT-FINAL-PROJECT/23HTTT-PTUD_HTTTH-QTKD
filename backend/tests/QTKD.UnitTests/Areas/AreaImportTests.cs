using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Import;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Areas;

// Area import: row rules, hierarchy order, children of invalid rows, re-check at save time, failed save.
public sealed class AreaImportTests
{
    private static readonly Area Port = Existing("KV-CL", "Cảng Cát Lái", 1, null);
    private static readonly Area Yard = Existing("KV-CL-B1", "Bãi container B1", 2, Port);
    private static readonly Area Block = Existing("KV-CL-B1-A1", "Khu A1", 3, Yard);
    private static readonly Area Closed = Existing("KV-CL-B2", "Bến B2", 2, Port, ActiveStatus.Suspended);

    private readonly Actor manager = new(Guid.NewGuid(), "OperationsManager", Guid.NewGuid(), "Võ Thanh Sơn");
    private readonly FakeRepository repository = new([Port, Yard, Block, Closed]);
    private readonly FakeWorkbook workbook = new();
    private readonly FakeStorage storage = new();
    private readonly FakeGeocoder geocoder = new();

    private AreaImportService Service() => new(repository, workbook, storage, TimeProvider.System, geocoder);

    private static Area Existing(string code, string name, int level, Area? parent, ActiveStatus status = ActiveStatus.Active) => new()
    {
        AreaId = Guid.NewGuid(), AreaCode = code, AreaName = name, AreaType = "BAI_CY", Level = level, Status = status,
        ParentAreaId = parent?.AreaId, HierarchyPath = $"{parent?.HierarchyPath}/{code}", AreaM2 = 100, Capacity = 10,
    };

    private static AreaImportRow Row(int row, string? code, string? name = null, string? parent = null, string? type = "BAI_CY",
        string? area = "1000", string? capacity = "50", string? address = null) =>
        new(row, code, name ?? $"Khu {code}", type, parent, address, area, capacity, null);

    private static AreaImportRowResult At(IReadOnlyList<AreaImportRowResult> rows, int row) => rows.Single(r => r.Row == row);

    [Fact]
    public void Row_rules_match_single_area_creation()
    {
        var lines = AreaImportService.Evaluate([
            Row(2, null), Row(3, "kv hp"), Row(4, "KV-T", type: "KHO_X"), Row(5, "KV-A", area: "-5"), Row(6, "KV-C", capacity: "abc"),
            Row(7, "KV-OK", type: "cang", address: " Đình Vũ, Hải Phòng "),
        ], repository.Areas);

        Assert.Equal(["Thiếu mã khu vực"], lines[0].Errors);
        Assert.Contains("chữ hoa", lines[1].Errors.Single());
        Assert.Equal(["Mã loại mặt bằng KHO_X không thuộc danh mục"], lines[2].Errors);
        Assert.Equal(["Diện tích phải là số dương"], lines[3].Errors);
        Assert.Equal(["Sức chứa thiết kế phải là số dương"], lines[4].Errors);
        Assert.True(lines[5].Valid);
        Assert.Equal(("CANG", "Đình Vũ, Hải Phòng", 1), (lines[5].Type, lines[5].Address, lines[5].Level));
    }

    [Fact]
    public void Codes_and_names_must_be_unique_in_catalog_and_file()
    {
        var lines = AreaImportService.Evaluate([
            Row(2, "KV-CL-B1", "Bãi mới", "KV-CL"), Row(3, "KV-N1", "Bãi container B1", "KV-CL"),
            Row(4, "KV-N2", "Bãi X", "KV-CL"), Row(5, "kv-n2", "Bãi Y", "KV-CL"), Row(6, "KV-N3", "bãi x", "KV-CL"),
        ], repository.Areas);

        Assert.Equal(["Mã khu vực đã tồn tại trong danh mục"], lines[0].Errors);
        Assert.Equal(["Tên khu vực đã tồn tại trong cùng khu vực cha"], lines[1].Errors);
        Assert.True(lines[2].Valid);
        Assert.Equal(["Mã khu vực trùng với dòng 4"], lines[3].Errors);
        Assert.Equal(["Tên khu vực trùng với dòng 4 cùng khu vực cha"], lines[4].Errors);
    }

    [Fact]
    public void Parents_are_resolved_from_catalog_or_file_regardless_of_row_order()
    {
        var lines = AreaImportService.Evaluate([
            Row(2, "KV-HP-B1-A", parent: "KV-HP-B1"), Row(3, "KV-HP-B1", parent: "KV-HP"), Row(4, "KV-HP"),
            Row(5, "KV-CL-B3", parent: "KV-CL"),
        ], repository.Areas);

        Assert.All(lines, l => Assert.True(l.Valid));
        Assert.Equal([3, 2, 1, 2], lines.Select(l => l.Level!.Value));
        Assert.Same(lines[1], lines[0].FileParent);
        Assert.Same(Port, lines[3].Parent);
    }

    [Fact]
    public void Children_of_an_invalid_row_and_hierarchy_violations_are_reported()
    {
        var lines = AreaImportService.Evaluate([
            Row(2, "KV-HP-B2", parent: "KV-HP", area: "0"), Row(3, "KV-HP-B2-A", parent: "KV-HP-B2"), Row(4, "KV-HP"),
            Row(5, "KV-X", parent: "KV-XX"), Row(6, "KV-D4", parent: "KV-CL-B1-A1"), Row(7, "KV-S", parent: "KV-CL-B2"),
            Row(8, "KV-P", parent: "KV-Q"), Row(9, "KV-Q", parent: "KV-P"),
        ], repository.Areas);

        Assert.Equal(["Diện tích phải là số dương"], lines[0].Errors);
        Assert.Equal(["Khu vực cha ở dòng 2 không hợp lệ"], lines[1].Errors);
        Assert.Equal(3, lines[1].Level);
        Assert.Equal(["Khu vực cha KV-XX không tồn tại"], lines[3].Errors);
        Assert.Null(lines[3].Level);
        Assert.Equal(["Vượt quá 3 cấp phân cấp"], lines[4].Errors);
        Assert.Equal(4, lines[4].Level);
        Assert.Equal(["Khu vực cha KV-CL-B2 đang tạm ngưng"], lines[5].Errors);
        Assert.False(lines[6].Valid);
        Assert.False(lines[7].Valid);
    }

    [Fact]
    public async Task Import_creates_parents_before_children_and_records_the_import()
    {
        workbook.Rows = [Row(2, "KV-HP-B1-A", parent: "KV-HP-B1"), Row(3, "KV-HP-B1", parent: "KV-HP"), Row(4, "KV-HP"), Row(5, "KV-BAD", area: "")];

        var result = await Service().ImportAsync(manager, "127.0.0.1", "hai-phong.xlsx", [1, 2, 3], CancellationToken.None);

        var code = $"NK-{DateTime.UtcNow.AddHours(7).Year}-008";
        Assert.Equal((code, 3, 1), (result.ImportCode, result.CreatedCount, result.ErrorCount));
        Assert.Equal(["KV-HP", "KV-HP-B1", "KV-HP-B1-A"], repository.Saved.Select(a => a.AreaCode));
        var leaf = repository.Saved[2];
        Assert.Equal(("/KV-HP/KV-HP-B1/KV-HP-B1-A", 3, repository.Saved[1].AreaId), (leaf.HierarchyPath, leaf.Level, leaf.ParentAreaId));
        Assert.All(repository.Audits, a => Assert.Contains($"lượt nhập {code}", a.Note));
        Assert.Equal(3, repository.Audits.Count);
        var import = repository.Import!;
        Assert.Equal(("hai-phong.xlsx", "key1", "key2", manager.Id), (import.FileName, import.FileKey, import.ReportKey, import.ImportedBy));
        Assert.Equal(("Lỗi", "Thiếu diện tích"), workbook.Reported![5]);
        Assert.Equal(0, storage.Discarded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rows_taken_since_the_check_are_reported_and_the_rest_imported(bool codeTaken)
    {
        workbook.Rows = [Row(2, "KV-CL-B5", "Bãi B5", "KV-CL"), Row(3, "KV-CL-B5-A", parent: "KV-CL-B5"), Row(4, "KV-CL-B6", parent: "KV-CL")];
        var check = await Service().CheckAsync("f.xlsx", [1], CancellationToken.None);
        Assert.Equal(3, check.ValidCount);

        repository.BeforeCatalogLock = () => repository.Areas.Add(codeTaken
            ? Existing("KV-CL-B5", "Bãi khác", 2, Port)
            : Existing("KV-CL-B9", "Bãi B5", 2, Port));
        var result = await Service().ImportAsync(manager, null, "f.xlsx", [1], CancellationToken.None);

        Assert.Equal((1, 2), (result.CreatedCount, result.ErrorCount));
        Assert.Equal(codeTaken ? "Mã khu vực đã tồn tại trong danh mục" : "Tên khu vực đã tồn tại trong cùng khu vực cha",
            At(result.Rows, 2).Note);
        Assert.Equal("Khu vực cha ở dòng 2 không hợp lệ", At(result.Rows, 3).Note);
        Assert.Equal("KV-CL-B6", Assert.Single(repository.Saved).AreaCode);
    }

    [Fact]
    public async Task Nothing_is_saved_when_no_row_is_valid_or_the_save_fails()
    {
        workbook.Rows = [Row(2, "KV-CL")];
        var none = await Assert.ThrowsAsync<BusinessException>(() => Service().ImportAsync(manager, null, "f.xlsx", [1], CancellationToken.None));
        Assert.Equal("IMPORT_NO_VALID_ROWS", none.Code);
        Assert.Equal(0, storage.Staged);

        workbook.Rows = [Row(2, "KV-NEW")];
        repository.Fail = true;
        var failed = await Assert.ThrowsAsync<BusinessException>(() => Service().ImportAsync(manager, null, "f.xlsx", [1], CancellationToken.None));
        Assert.Equal("IMPORT_SAVE_FAILED", failed.Code);
        Assert.Equal(2, storage.Discarded);
    }

    [Theory]
    [InlineData("khu-vuc.csv", 10)]
    [InlineData("khu-vuc.xlsx", 5 * 1024 * 1024 + 1)]
    public async Task Wrong_extension_or_size_is_rejected_before_reading(string name, int size)
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().CheckAsync(name, new byte[size], CancellationToken.None));
        Assert.Equal(("IMPORT_INVALID_FILE", 400), (error.Code, error.Status));
        Assert.Equal(0, workbook.Reads);
    }

    [Fact]
    public async Task Addresses_are_looked_up_once_at_import_and_misses_still_create_the_area()
    {
        geocoder.Known["Đình Vũ, Hải Phòng"] = "20.84, 106.77";
        workbook.Rows = [Row(2, "KV-HP", address: "Đình Vũ, Hải Phòng"), Row(3, "KV-HP-B1", parent: "KV-HP", address: "đình vũ, hải phòng"),
            Row(4, "KV-HP-B2", parent: "KV-HP", address: "Không có"), Row(5, "KV-HP-B3", parent: "KV-HP")];

        var check = await Service().CheckAsync("f.xlsx", [1], CancellationToken.None);
        Assert.Empty(geocoder.Asked);

        var result = await Service().ImportAsync(manager, null, "f.xlsx", [1], CancellationToken.None);

        Assert.Equal(["Đình Vũ, Hải Phòng", "Không có"], geocoder.Asked);
        Assert.Equal(["20.84, 106.77", "20.84, 106.77", null, null], repository.Saved.OrderBy(a => a.AreaCode).Select(a => a.Coordinates));
        Assert.Equal((4, 0), (result.CreatedCount, result.ErrorCount));
        Assert.True(At(result.Rows, 4).Valid);
        Assert.Equal("Không tìm được tọa độ từ địa chỉ", At(result.Rows, 4).Note);
        Assert.Null(At(result.Rows, 5).Note);
        Assert.Equal(("Hợp lệ", "Không tìm được tọa độ từ địa chỉ"), workbook.Reported![4]);
        Assert.All(check.Rows, r => Assert.Null(r.Note));
    }

    [Fact]
    public async Task Explicit_coordinates_are_validated_and_saved_without_geocoding()
    {
        workbook.Rows =
        [
            Row(2, "KV-T1", address: "Hải Phòng") with { Latitude = "20.84", Longitude = "106.77" },
            Row(3, "KV-T2") with { Latitude = "20.84" },
            Row(4, "KV-T3") with { Latitude = "20.84", Longitude = "181" },
        ];

        var preview = await Service().CheckAsync("f.xlsx", [1], CancellationToken.None);
        var saved = await Service().ImportAsync(manager, null, "f.xlsx", [1], CancellationToken.None);

        Assert.Equal((1, 2), (preview.ValidCount, preview.ErrorCount));
        Assert.Equal((1, 2), (saved.CreatedCount, saved.ErrorCount));
        Assert.Equal("20.84, 106.77", Assert.Single(repository.Saved).Coordinates);
        Assert.Empty(geocoder.Asked);
    }

    [Fact]
    public async Task Lookups_stop_after_the_per_import_limit()
    {
        workbook.Rows = Enumerable.Range(0, AreaImportService.MaxAddressLookups + 2)
            .Select(i => Row(i + 2, $"KV-N{i}", address: $"Địa chỉ {i}")).ToList();

        var result = await Service().ImportAsync(manager, null, "f.xlsx", [1], CancellationToken.None);

        Assert.Equal(AreaImportService.MaxAddressLookups, geocoder.Asked.Count);
        Assert.Contains("quá 60 địa chỉ", result.Rows[^1].Note);
        Assert.Equal(AreaImportService.MaxAddressLookups + 2, result.CreatedCount);
    }

    private sealed class FakeGeocoder : IAreaGeocoder
    {
        public Dictionary<string, string> Known { get; } = [];
        public List<string> Asked { get; } = [];

        public Task<string?> CoordinatesAsync(string address, CancellationToken ct)
        {
            Asked.Add(address);
            return Task.FromResult(Known.GetValueOrDefault(address));
        }
    }

    private sealed class FakeRepository(List<Area> areas) : IAreaImportRepository
    {
        public List<Area> Areas { get; } = areas;
        public List<Area> Saved { get; } = [];
        public List<AreaAuditEntry> Audits { get; } = [];
        public AreaImport? Import { get; private set; }
        public bool Fail { get; set; }

        public Action? BeforeCatalogLock { get; set; }

        public Task<T> WithCatalogLockAsync<T>(Func<Task<T>> save, CancellationToken ct)
        {
            BeforeCatalogLock?.Invoke();
            return save();
        }

        public Task<List<Area>> AreasAsync(CancellationToken ct) => Task.FromResult(Areas.ToList());
        public Task<string> NextCodeAsync(int year, CancellationToken ct) => Task.FromResult($"NK-{year}-008");

        public Task SaveAsync(AreaImport import, IReadOnlyList<Area> areas, IReadOnlyList<AreaAuditEntry> audits, CancellationToken ct)
        {
            if (Fail) throw new BusinessException("IMPORT_SAVE_FAILED", 409);
            Import = import;
            Saved.AddRange(areas);
            Audits.AddRange(audits);
            return Task.CompletedTask;
        }

        public Task<AreaImport?> FindAsync(string importCode, CancellationToken ct) => Task.FromResult(Import);
    }

    private sealed class FakeWorkbook : IAreaImportWorkbook
    {
        public IReadOnlyList<AreaImportRow> Rows { get; set; } = [];
        public IReadOnlyDictionary<int, (string Result, string? Note)>? Reported { get; private set; }
        public int Reads { get; private set; }

        public byte[] Template(IReadOnlyList<AreaImportType> types) => [1];

        public IReadOnlyList<AreaImportRow> Read(byte[] content)
        {
            Reads++;
            return Rows;
        }

        public byte[] Report(byte[] content, IReadOnlyDictionary<int, (string Result, string? Note)> results)
        {
            Reported = results;
            return [9];
        }
    }

    private sealed class FakeStorage : IContractFileStorage
    {
        public int Staged { get; private set; }
        public int Discarded { get; private set; }

        public Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct)
        {
            Staged++;
            return Task.FromResult(new StagedContractFile { Name = filename, Size = length, StorageKey = $"key{Staged}" });
        }

        public void Discard(StagedContractFile file) => Discarded++;
        public Stream Open(FileMetadata file) => new MemoryStream();
    }
}
