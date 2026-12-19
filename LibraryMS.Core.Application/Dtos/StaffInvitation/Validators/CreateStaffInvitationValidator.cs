using FluentValidation;

namespace LibraryMS.Core.Application.Dtos.StaffInvitation.Validators
{
    public class CreateStaffInvitationValidator : AbstractValidator<CreateStaffInvitationDto>
    {
        public CreateStaffInvitationValidator()
        {
            RuleFor(invitation => invitation.Name)
                .NotEmpty()
                .MaximumLength(50);

            RuleFor(invitation => invitation.LastName)
                .NotEmpty()
                .MaximumLength(50);

            RuleFor(invitation => invitation.Email)
                .NotEmpty()
                .EmailAddress()
                .MaximumLength(100);

            RuleFor(invitation => invitation.UniversityId)
                .NotEmpty()
                .Length(5, 20);
        }
    }
}
