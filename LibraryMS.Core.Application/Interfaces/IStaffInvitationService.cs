using LibraryMS.Core.Application.Dtos.StaffInvitation;

namespace LibraryMS.Core.Application.Interfaces
{
    public interface IStaffInvitationService
    {
        Task<StaffInvitationDto> CreateAsync(CreateStaffInvitationDto dto, string actorUserId);
        Task<List<StaffInvitationDto>> GetAllAsync();
        Task<StaffInvitationDto> ResendAsync(Guid invitationId, string actorUserId);
        Task RevokeAsync(Guid invitationId, string actorUserId);
        Task AcceptAsync(AcceptStaffInvitationDto dto);
    }
}
