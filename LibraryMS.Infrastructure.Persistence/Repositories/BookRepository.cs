using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Infrastructure.Persistence.Contexts;
using LibraryMS.Infrastructure.Persistence.Repositories.Base;
using Microsoft.EntityFrameworkCore;

namespace LibraryMS.Infrastructure.Persistence.Repositories
{
    public class BookRepository : GenericRepository<Book>, IBookRepository
    {

        private new readonly LibraryMSContext _context;

        public BookRepository(LibraryMSContext context) : base(context)
        {
            _context = context;
        }

        public async Task<Book?> AddBookWithCategories(Book entity, List<int> categoryIds)
        {
            try
            {
                if (entity == null)
                    throw new ArgumentNullException(nameof(entity));


                await _context.Set<Book>().AddAsync(entity);

                entity.BookCategories = categoryIds
                 .Select(cId => new BookCategory { BookId = entity.BookId, CategoryId = cId })
                 .ToList();

                await _context.SaveChangesAsync();

                return await _context.Books
                        .Include(b => b.BookCategories)
                        .ThenInclude(bc => bc.Category)
                        .FirstOrDefaultAsync(b => b.BookId == entity.BookId);

            }
            catch (ArgumentNullException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new Exception($"Error adding book.", ex);
            }

        }

        public async Task<Book?> EditBookWithCategories(Book newEntity, int id, List<int> categoryIds)
        {
            try
            {
                var currentEntity = await _context.Books
                     .Include(b => b.BookCategories)
                     .FirstOrDefaultAsync(b => b.BookId == id);

                if (currentEntity == null)
                    return null;

                _context.Entry(currentEntity).CurrentValues.SetValues(newEntity);
                _context.Entry(currentEntity).Property("CreatedAt").IsModified = false; // Avoid updating createdAt
                currentEntity.BookCategories?.Clear();
                currentEntity.BookCategories = categoryIds
                    .Select(cId => new BookCategory { BookId = id, CategoryId = cId })
                    .ToList();

                await _context.SaveChangesAsync();

                return await _context.Books
                        .Include(b => b.BookCategories)
                        .ThenInclude(bc => bc.Category)
                        .FirstOrDefaultAsync(b => b.BookId == id);

            }
            catch (Exception ex)
            {
                throw new Exception($"Error updating book with Id {id}.", ex);
            }
        }

        public async Task<bool> TryDecrementAvailableCopiesAsync(int bookId)
        {
            if (_context.Database.IsNpgsql())
            {
                var affected = await _context.Books
                    .Where(b => b.BookId == bookId && b.AvailableCopies > 0)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(b => b.AvailableCopies, b => b.AvailableCopies - 1));

                return affected > 0;
            }

            var book = await _context.Books.FindAsync(bookId);

            if (book == null || book.AvailableCopies <= 0)
                return false;

            book.AvailableCopies -= 1;
            return true;
        }

        public async Task<bool> TryIncrementAvailableCopiesAsync(int bookId)
        {
            if (_context.Database.IsNpgsql())
            {
                var affected = await _context.Books
                    .Where(b => b.BookId == bookId && b.AvailableCopies < b.TotalCopies)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(b => b.AvailableCopies, b => b.AvailableCopies + 1));

                return affected > 0;
            }

            var book = await _context.Books.FindAsync(bookId);

            if (book == null || book.AvailableCopies >= book.TotalCopies)
                return false;

            book.AvailableCopies += 1;
            return true;
        }

        public async Task<int> CountCommittedCopiesAsync(int bookId)
        {
            var activeLoans = await _context.BorrowRecords
                .CountAsync(br => br.BookId == bookId && br.ReturnDate == null);

            var reservedCopies = await _context.BorrowingRequests
                .CountAsync(br => br.BookId == bookId && br.Status == BorrowingRequestStatus.Approved);

            return activeLoans + reservedCopies;
        }
    }
}
