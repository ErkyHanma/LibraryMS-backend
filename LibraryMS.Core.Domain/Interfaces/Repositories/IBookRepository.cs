using LibraryMS.Core.Domain.Entities;
using LibraryMS.Infrastructure.Persistence.Repositories.Base;

namespace LibraryMS.Core.Domain.Interfaces.Repositories
{
    public interface IBookRepository : IGenericRepository<Book>
    {
        Task<Book?> AddBookWithCategories(Book entity, List<int> categoryIds);
        Task<Book?> EditBookWithCategories(Book newEntity, int id, List<int> categoryIds);
        Task<bool> TryDecrementAvailableCopiesAsync(int bookId);
        Task<bool> TryIncrementAvailableCopiesAsync(int bookId);
        Task<int> CountCommittedCopiesAsync(int bookId);
    }
}
