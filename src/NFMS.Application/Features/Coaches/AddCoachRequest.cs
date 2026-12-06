using NFMS.Domain.Enums;

namespace NFMS.Application.Features.Coaches;

public record AddCoachRequest(
    string FullName,
    string Email,
    string Password,
    CoachRole Role,
    CoachSpecialty Specialty);
