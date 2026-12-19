namespace LibraryMS.Core.Application.Dtos.User
{
    public class CirculationMemberDto
    {
        public required string Id { get; set; }
        public required string Name { get; set; }
        public required string LastName { get; set; }
        public required string UniversityId { get; set; }
    }
}
