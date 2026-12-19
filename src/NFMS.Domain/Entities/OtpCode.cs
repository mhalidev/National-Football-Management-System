using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class OtpCode : BaseEntity
{
    public string UserId { get; set; } = default!;
    public OtpPurpose Purpose { get; set; }
    public string CodeHash { get; set; } = default!;
    public DateTime ExpiresAtUtc { get; set; }
    public int Attempts { get; set; }
    public DateTime? ConsumedAtUtc { get; set; }
}
