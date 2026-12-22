namespace ERP.DataAccess;

/// <summary>İşlemi yapan firma ve kullanıcı.</summary>
public interface ICurrentTenant
{
    Guid TenantId { get; }
    Guid? UserId { get; }
    string? Username => null;
}
