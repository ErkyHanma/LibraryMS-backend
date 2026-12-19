using FluentValidation;

namespace LibraryMS.Core.Application.Dtos.BorrowingRequest.Validators
{
    public class CreateBorrowingRequestValidator : AbstractValidator<CreateBorrowingRequestDto>
    {
        public CreateBorrowingRequestValidator()
        {
            RuleFor(x => x.BookId)
                .GreaterThan(0)
                .WithMessage("BookId must be a valid ID.");
        }
    }
}
