using FluentValidation;

namespace LibraryMS.Core.Application.Dtos.StaffInvitation.Validators
{
    public class AcceptStaffInvitationValidator : AbstractValidator<AcceptStaffInvitationDto>
    {
        public AcceptStaffInvitationValidator()
        {
            RuleFor(invitation => invitation.Token)
                .NotEmpty();

            RuleFor(invitation => invitation.Password)
                .NotEmpty()
                .MinimumLength(8)
                .MaximumLength(100);

            RuleFor(invitation => invitation.ConfirmPassword)
                .Equal(invitation => invitation.Password);
        }
    }
}
