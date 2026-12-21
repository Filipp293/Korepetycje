using Korepetycje.Api.DTO;

namespace Korepetycje.Api.Services
{
    public interface IAuthService
    {
        Task<(bool Success, string Message, AuthResponseDto? Data)> RegisterAsync(RegisterRequestDto request);
        Task<(bool Success, string Message, AuthResponseDto? Data)> LoginAsync(LoginRequestDto request);
        Task<(bool Success, string Message)> ConfirmEmailAsync(string token);
        Task<(bool Success, string Message)> RequestPasswordResetAsync(string email);
        Task<(bool Success, string Message, string? Email)> ResetPasswordAsync(string token, string newPassword);
        Task<(bool Success, string Message, string? TutorId)> AssignTutorByInviteCodeAsync(string parentId, string inviteCode);
        Task<(bool HasTutor, string? TutorId, string? TutorName)> GetAssignedTutorAsync(string parentId);
    }
}
