using Esop.Api.Models.Dtos.Common;

namespace Esop.Api.Models.Dtos.Admin;

public class DocumentAdminBrief
{
    public Guid Id { get; set; }
    public string DocType { get; set; } = default!;
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string CurrentVersion { get; set; } = default!;
    public bool IsEnabled { get; set; }
    public string? Remark { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class DocumentUploadResult
{
    public Guid VersionId { get; set; }
    public string Version { get; set; } = default!;
    public string FilePath { get; set; } = default!;
    public long FileSize { get; set; }
    public string Sha256 { get; set; } = default!;
    public string ETag { get; set; } = default!;
}

public class DocumentVersionAdminDto
{
    public Guid Id { get; set; }
    public string Version { get; set; } = default!;
    public string FilePath { get; set; } = default!;
    public long FileSize { get; set; }
    public string Sha256 { get; set; } = default!;
    public string? ETag { get; set; }
    public string? RemoteHash { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public string? Remark { get; set; }
}
