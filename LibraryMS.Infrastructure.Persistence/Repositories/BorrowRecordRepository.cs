using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Infrastructure.Persistence.Contexts;
using LibraryMS.Infrastructure.Persistence.Repositories.Base;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Net;

namespace LibraryMS.Infrastructure.Persistence.Repositories
{
    public class BorrowRecordRepository : GenericRepository<BorrowRecord>, IBorrowRecordRepository
    {

        private new readonly LibraryMSContext _context;
        private readonly IBookRepository _bookRepository;

        public BorrowRecordRepository(LibraryMSContext context) : this(context, new BookRepository(context))
        {
        }

        public BorrowRecordRepository(LibraryMSContext context, IBookRepository bookRepository) : base(context)
        {
            _context = context;
            _bookRepository = bookRepository;
        }

        public override async Task<BorrowRecord?> AddAsync(BorrowRecord entity)
        {
            if (entity == null)
                throw new ArgumentNullException(nameof(entity), "Borrow record cannot be null");

            await using var transaction = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                var book = await _context.Set<Book>().FindAsync(entity.BookId);

                if (book == null)
                    throw ApiException.NotFound(
                        $"Book with ID {entity.BookId} not found");

                var reserved = await _bookRepository.TryDecrementAvailableCopiesAsync(entity.BookId);

                if (!reserved)
                    throw ApiException.BadRequest(
                        $"Cannot borrow book '{book.Title}'. No copies available");

                await _context.Set<BorrowRecord>().AddAsync(entity);
                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                await _context.Entry(book).ReloadAsync();
                entity.Book = book;

                return entity;
            }
            catch (ApiException)
            {
                throw;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw ApiException.Conflict("The book copy was modified by another operation. Please retry.");
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                if (ex.InnerException is PostgresException pg &&
                    pg.ConstraintName == "IX_BorrowRecords_UserId_BookId_Active")
                {
                    throw ApiException.Conflict("This member already has this title on loan.");
                }

                throw ApiException.Conflict("The borrow record conflicts with an existing record.");
            }
            catch (Exception ex)
            {
                throw new ApiException(
                    $"Unexpected error creating borrow record for user '{entity.UserId}' and book ID {entity.BookId}: {ex.Message}",
                    (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<bool> ReturnBorrowedRecordAsync(int borrowedRecordId, string? returnedByUserId = null)
        {
            await using var transaction = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                var borrowedRecord = await _context.Set<BorrowRecord>().FindAsync(borrowedRecordId);

                if (borrowedRecord == null)
                    throw ApiException.NotFound($"Borrowed record with ID {borrowedRecordId} not found");

                if (borrowedRecord.ReturnDate != null)
                    throw ApiException.BadRequest($"This borrowed record is already returned.");

                var borrowedBook = await _context.Set<Book>().FindAsync(borrowedRecord.BookId);

                if (borrowedBook == null)
                    throw ApiException.NotFound($"Borrowed Book not found");

                var released = await _bookRepository.TryIncrementAvailableCopiesAsync(borrowedRecord.BookId);

                if (!released)
                    throw ApiException.Conflict(
                        $"Cannot return '{borrowedBook.Title}'. Available copies are already at the total owned copies.");

                var now = DateTime.UtcNow;
                borrowedRecord.ReturnDate = now;
                borrowedRecord.ReturnedByUserId = returnedByUserId;
                borrowedRecord.UpdatedAt = now;

                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                return true;
            }
            catch (ApiException)
            {
                throw;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw ApiException.Conflict("The borrow record was modified by another operation. Please retry.");
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                throw ApiException.Conflict("The return conflicts with the current book availability. Please retry.");
            }
            catch (Exception ex)
            {
                throw new ApiException(
                    $"Unexpected error returning borrow record: {ex.Message}",
                    (int)HttpStatusCode.InternalServerError);
            }
        }

        private static bool IsConstraintViolation(DbUpdateException ex)
            => ex.InnerException is PostgresException pg &&
               (pg.SqlState == PostgresErrorCodes.UniqueViolation ||
                pg.SqlState == PostgresErrorCodes.CheckViolation);
    }
}
