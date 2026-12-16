using LibraryMS.Core.Application.Exceptions;
using LibraryMS.Core.Domain.Common.Enum;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Core.Domain.Interfaces.Repositories;
using LibraryMS.Infrastructure.Persistence.Contexts;
using LibraryMS.Infrastructure.Persistence.Repositories.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LibraryMS.Infrastructure.Persistence.Repositories
{
    public class BorrowingRequestRepository : GenericRepository<BorrowingRequest>, IBorrowingRequestRepository
    {
        private new readonly LibraryMSContext _context;
        private readonly IBookRepository _bookRepository;

        public BorrowingRequestRepository(LibraryMSContext context, IBookRepository bookRepository) : base(context)
        {
            _context = context;
            _bookRepository = bookRepository;
        }

        public override async Task<BorrowingRequest?> AddAsync(BorrowingRequest entity)
        {
            if (entity == null)
                throw new ArgumentNullException(nameof(entity), "Borrowing request cannot be null");

            try
            {
                await _context.BorrowingRequests.AddAsync(entity);
                await _context.SaveChangesAsync();
                return entity;
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                throw ApiException.Conflict("A pending or approved request already exists for this book.");
            }
        }

        public async Task<BorrowingRequest?> GetByIdWithDetailsAsync(int id)
        {
            return await _context.BorrowingRequests
                .Include(br => br.Book)
                .ThenInclude(b => b!.BookCategories)
                .ThenInclude(bc => bc.Category)
                .Include(br => br.PickupPasses)
                .Include(br => br.BorrowRecord)
                .FirstOrDefaultAsync(br => br.BorrowingRequestId == id);
        }

        public async Task<PickupPass?> GetActivePickupPassByTokenHashAsync(string tokenHash)
        {
            return await _context.PickupPasses
                .Include(p => p.BorrowingRequest)
                .ThenInclude(br => br!.Book)
                .ThenInclude(b => b!.BookCategories)
                .ThenInclude(bc => bc.Category)
                .FirstOrDefaultAsync(p =>
                    p.TokenHash == tokenHash &&
                    p.UsedAt == null &&
                    p.RevokedAt == null);
        }

        public async Task<PickupPass?> GetActivePickupPassByRequestIdAsync(int borrowingRequestId)
        {
            return await _context.PickupPasses
                .FirstOrDefaultAsync(p =>
                    p.BorrowingRequestId == borrowingRequestId &&
                    p.UsedAt == null &&
                    p.RevokedAt == null);
        }

        public async Task<BorrowingRequest> ApproveAsync(
            int borrowingRequestId,
            string reviewedByUserId,
            DateTime reviewedAt,
            DateTime pickupExpiresAt,
            PickupPass pickupPass)
        {
            await using var transaction = await BeginTransactionIfSupportedAsync();

            try
            {
                var request = await _context.BorrowingRequests
                    .Include(br => br.Book)
                    .ThenInclude(b => b!.BookCategories)
                    .ThenInclude(bc => bc.Category)
                    .FirstOrDefaultAsync(br => br.BorrowingRequestId == borrowingRequestId)
                    ?? throw ApiException.NotFound($"Borrowing request with ID {borrowingRequestId} not found.");

                if (request.Status != BorrowingRequestStatus.Pending)
                    throw ApiException.Conflict("Only pending requests can be approved.");

                var reserved = await _bookRepository.TryDecrementAvailableCopiesAsync(request.BookId);

                if (!reserved)
                    throw ApiException.Conflict(
                        $"No copies of '{request.Book?.Title ?? "this book"}' are available.");

                request.Status = BorrowingRequestStatus.Approved;
                request.ReviewedByUserId = reviewedByUserId;
                request.ReviewedAt = reviewedAt;
                request.PickupExpiresAt = pickupExpiresAt;
                request.UpdatedAt = reviewedAt;

                pickupPass.BorrowingRequestId = request.BorrowingRequestId;
                pickupPass.CreatedAt = reviewedAt;

                await _context.PickupPasses.AddAsync(pickupPass);
                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                if (request.Book != null)
                    await _context.Entry(request.Book).ReloadAsync();

                request.PickupPasses = new List<PickupPass> { pickupPass };
                return request;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw ApiException.Conflict("The request was modified by another operation. Please retry.");
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                throw ApiException.Conflict("The request conflicts with another operation. Please retry.");
            }
        }

        public async Task<BorrowingRequest> RejectAsync(
            int borrowingRequestId,
            string reviewedByUserId,
            DateTime reviewedAt,
            string? rejectionReason)
        {
            await using var transaction = await BeginTransactionIfSupportedAsync();

            try
            {
                var request = await _context.BorrowingRequests
                    .Include(br => br.Book)
                    .ThenInclude(b => b!.BookCategories)
                    .ThenInclude(bc => bc.Category)
                    .FirstOrDefaultAsync(br => br.BorrowingRequestId == borrowingRequestId)
                    ?? throw ApiException.NotFound($"Borrowing request with ID {borrowingRequestId} not found.");

                if (request.Status != BorrowingRequestStatus.Pending)
                    throw ApiException.Conflict("Only pending requests can be rejected.");

                request.Status = BorrowingRequestStatus.Rejected;
                request.ReviewedByUserId = reviewedByUserId;
                request.ReviewedAt = reviewedAt;
                request.RejectionReason = rejectionReason;
                request.UpdatedAt = reviewedAt;

                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                return request;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw ApiException.Conflict("The request was modified by another operation. Please retry.");
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                throw ApiException.Conflict("The request conflicts with another operation. Please retry.");
            }
        }

        public async Task<BorrowingRequest> CancelAsync(int borrowingRequestId, DateTime cancelledAt)
        {
            await using var transaction = await BeginTransactionIfSupportedAsync();

            try
            {
                var request = await _context.BorrowingRequests
                    .Include(br => br.Book)
                    .ThenInclude(b => b!.BookCategories)
                    .ThenInclude(bc => bc.Category)
                    .Include(br => br.PickupPasses)
                    .FirstOrDefaultAsync(br => br.BorrowingRequestId == borrowingRequestId)
                    ?? throw ApiException.NotFound($"Borrowing request with ID {borrowingRequestId} not found.");

                if (request.Status != BorrowingRequestStatus.Pending &&
                    request.Status != BorrowingRequestStatus.Approved)
                    throw ApiException.Conflict("Only pending or approved requests can be cancelled.");

                if (request.Status == BorrowingRequestStatus.Approved)
                {
                    var released = await _bookRepository.TryIncrementAvailableCopiesAsync(request.BookId);

                    if (!released)
                        throw ApiException.Conflict("Unable to release the reserved copy for this request.");

                    foreach (var pickupPass in request.PickupPasses.Where(p => p.UsedAt == null && p.RevokedAt == null))
                        pickupPass.RevokedAt = cancelledAt;
                }

                request.Status = BorrowingRequestStatus.Cancelled;
                request.CancelledAt = cancelledAt;
                request.UpdatedAt = cancelledAt;

                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                if (request.Book != null)
                    await _context.Entry(request.Book).ReloadAsync();

                return request;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw ApiException.Conflict("The request was modified by another operation. Please retry.");
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                throw ApiException.Conflict("The request conflicts with another operation. Please retry.");
            }
        }

        public async Task<List<BorrowingRequest>> ExpireDueAsync(DateTime now)
        {
            var dueRequests = await _context.BorrowingRequests
                .Include(br => br.Book)
                .Include(br => br.PickupPasses)
                .Where(br =>
                    br.Status == BorrowingRequestStatus.Approved &&
                    br.PickupExpiresAt != null &&
                    br.PickupExpiresAt < now)
                .ToListAsync();

            if (dueRequests.Count == 0)
                return dueRequests;

            await using var transaction = await BeginTransactionIfSupportedAsync();

            try
            {
                foreach (var request in dueRequests)
                {
                    await _bookRepository.TryIncrementAvailableCopiesAsync(request.BookId);

                    foreach (var pickupPass in request.PickupPasses.Where(p => p.UsedAt == null && p.RevokedAt == null))
                        pickupPass.RevokedAt = now;

                    request.Status = BorrowingRequestStatus.Expired;
                    request.UpdatedAt = now;
                }

                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                // The expired requests and their books are now stale in the tracker.
                _context.ChangeTracker.Clear();

                return dueRequests;
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();
                return new List<BorrowingRequest>();
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                _context.ChangeTracker.Clear();
                return new List<BorrowingRequest>();
            }
        }

        public async Task<BorrowRecord> CheckoutAsync(
            int pickupPassId,
            string processedByUserId,
            DateTime now,
            string receiptId,
            DateTime dueDate)
        {
            await using var transaction = await BeginTransactionIfSupportedAsync();

            try
            {
                var pickupPass = await _context.PickupPasses
                    .Include(p => p.BorrowingRequest)
                    .ThenInclude(br => br!.Book)
                    .ThenInclude(b => b!.BookCategories)
                    .ThenInclude(bc => bc.Category)
                    .FirstOrDefaultAsync(p => p.PickupPassId == pickupPassId)
                    ?? throw ApiException.NotFound("Pickup pass not found.");

                if (pickupPass.UsedAt != null || pickupPass.RevokedAt != null)
                    throw ApiException.Conflict("This pickup pass has already been used or revoked.");

                var request = pickupPass.BorrowingRequest
                    ?? throw ApiException.NotFound("Borrowing request not found.");

                if (request.Status != BorrowingRequestStatus.Approved)
                    throw ApiException.Conflict("Only approved requests can be checked out.");

                if (request.PickupExpiresAt != null && request.PickupExpiresAt < now)
                    throw ApiException.Conflict("The pickup window has expired.");

                var borrowRecord = new BorrowRecord
                {
                    UserId = request.UserId,
                    BookId = request.BookId,
                    ReceiptId = receiptId,
                    BorrowingRequestId = request.BorrowingRequestId,
                    ProcessedByUserId = processedByUserId,
                    BorrowDate = now,
                    DueDate = dueDate,
                    CreatedAt = now
                };

                await _context.BorrowRecords.AddAsync(borrowRecord);

                pickupPass.UsedAt = now;
                request.Status = BorrowingRequestStatus.Fulfilled;
                request.UpdatedAt = now;

                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                borrowRecord.Book = request.Book;
                return borrowRecord;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw ApiException.Conflict("The request or pickup pass was modified by another operation. Please retry.");
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                throw ApiException.Conflict("The checkout conflicts with an existing record. Please retry.");
            }
        }

        private async Task<IDbContextTransaction?> BeginTransactionIfSupportedAsync()
        {
            if (_context.Database.IsRelational())
                return await _context.Database.BeginTransactionAsync();

            return null;
        }

        private static bool IsConstraintViolation(DbUpdateException ex)
            => ex.InnerException is PostgresException pg &&
               (pg.SqlState == PostgresErrorCodes.UniqueViolation ||
                pg.SqlState == PostgresErrorCodes.CheckViolation);
    }
}
