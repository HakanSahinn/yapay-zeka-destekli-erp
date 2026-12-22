namespace ERP.Entities;

/// <summary>Bütün tabloların ortak alanları. RowVersion, eş zamanlı değişikliği yakalar.</summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; private set; } = [];
}
