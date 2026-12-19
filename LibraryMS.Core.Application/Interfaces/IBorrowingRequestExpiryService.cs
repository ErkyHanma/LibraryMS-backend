namespace LibraryMS.Core.Application.Interfaces
{
    public interface IBorrowingRequestExpiryService
    {
        Task ExpireDueAsync();
    }
}
