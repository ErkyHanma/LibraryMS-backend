using FluentValidation;

namespace LibraryMS.Core.Application.Dtos.BorrowingRequest.Validators
{
    public class RejectBorrowingRequestValidator : AbstractValidator<RejectBorrowingRequestDto>
    {
        public RejectBorrowingRequestValidator()
        {
            RuleFor(x => x.RejectionReason)
                .MaximumLength(500)
                .WithMessage("Rejection reason cannot exceed 500 characters.");
        }
    }
}
