using FluentValidation;

namespace LibraryMS.Core.Application.Dtos.BorrowingRequest.Validators
{
    public class CheckoutPickupPassValidator : AbstractValidator<CheckoutPickupPassDto>
    {
        public CheckoutPickupPassValidator()
        {
            RuleFor(x => x.Token)
                .NotEmpty()
                .WithMessage("Pickup token is required.")
                .MaximumLength(500);
        }
    }
}
