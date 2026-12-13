namespace LibraryMS.Core.Application.Dtos.StaffInvitation
{
    public class AcceptStaffInvitationDto
    {
        public required string Token { get; set; }
        public required string Password { get; set; }
        public required string ConfirmPassword { get; set; }
    }
}
