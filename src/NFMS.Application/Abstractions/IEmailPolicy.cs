namespace NFMS.Application.Abstractions;

public interface IEmailPolicy
{
    // Returns an error message, or null when the address looks like a real, mail-capable address.
    Task<string?> ValidateAsync(string email, CancellationToken ct = default);
}
