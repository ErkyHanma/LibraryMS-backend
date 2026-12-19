namespace LibraryMS.Core.Application.Dtos.StaffInvitation
{
    public class CreateStaffInvitationDto
    {
        public required string Name { get; set; }
        public required string LastName { get; set; }
        public required string Email { get; set; }
        public required string UniversityId { get; set; }
    }
}
