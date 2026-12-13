using Asp.Versioning;
using LibraryMS.Core.Application.Dtos.BorrowRecord;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryMS.WebApi.Controllers.v1
{
    [ApiVersion("1.0")]
    public class BorrowRecordsController : BaseController
    {

        private readonly IBorrowRecordService _borrowRecordService;
        public BorrowRecordsController(IBorrowRecordService borrowRecordService)
        {
            _borrowRecordService = borrowRecordService;
        }

        // GET
        [HttpGet]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowRecordDto))]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAllBorrowRecord(
            [FromQuery] int page,
            [FromQuery] int limit,
            [FromQuery] string? search,
            [FromQuery] string? status,
            [FromQuery] string? order)

        {
            var actorRole = Roles.Admin;
            if (User.IsInRole(nameof(Roles.Librarian)))
                actorRole = Roles.Librarian;

            var dtoList = await _borrowRecordService.GetAllAsync(search, status, order, page, limit, actorRole);
            return Ok(dtoList);

        }

        // GET
        [HttpGet("user/{userId}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.User)}, {nameof(Roles.Demo)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowRecordDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAllBorrowRecordByUserId(
            string userId,
            [FromQuery] int page,
            [FromQuery] int limit,
            [FromQuery] string? search,
            [FromQuery] string? status,
            [FromQuery] string? order)

        {
            var currentUserId = CurrentUserId;

            if (string.IsNullOrEmpty(currentUserId))
                return Unauthorized();

            var isAdmin = User.IsInRole(nameof(Roles.Admin));
            var dtoList = await _borrowRecordService.GetAllByUserIdAsync(userId, currentUserId, isAdmin, search, status, order, page, limit);
            return Ok(dtoList);
        }

        // GET
        [HttpGet("receipt/{receiptId}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowRecordVerificationDto))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> VerifyReceipt(string receiptId)
        {
            var dto = await _borrowRecordService.GetByReceiptIdAsync(receiptId);

            if (dto == null)
                return NotFound($"Receipt with ID {receiptId} not found");

            return Ok(dto);
        }

        // GET
        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.User)}, {nameof(Roles.Demo)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowRecordDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetBorrowRecordById(int id)
        {
            var currentUserId = CurrentUserId;

            if (string.IsNullOrEmpty(currentUserId))
                return Unauthorized();

            var isAdmin = User.IsInRole(nameof(Roles.Admin));
            var dto = await _borrowRecordService.GetById(id, currentUserId, isAdmin);

            if (dto == null)
                return NotFound($"Borrow record with ID {id} not found");

            return Ok(dto);
        }


        // POST
        [HttpPost]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(BorrowRecordDto))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> AddBorrowRecord([FromBody] AddBorrowRecordDto dto)
        {
            dto.ProcessedByUserId = CurrentUserId;
            var addedBorrowRecord = await _borrowRecordService.AddBorrowRecordAsync(dto);

            if (addedBorrowRecord == null)
            {
                return BadRequest("Failed to borrow record.");
            }

            return StatusCode(StatusCodes.Status201Created, addedBorrowRecord);

        }

        // PATCH
        [HttpPatch("{id}/return")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}, {nameof(Roles.User)}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> ReturnBorrowRecord(int id)
        {
            var currentUserId = CurrentUserId;

            if (string.IsNullOrEmpty(currentUserId))
                return Unauthorized();

            var isSuccess = await _borrowRecordService.ReturnBorrowedRecordAsync(
                id,
                currentUserId,
                GetCurrentRole());
            if (!isSuccess)
                return BadRequest("Failed to return borrow record.");

            return Ok(new { message = "Book returned successfully." });
        }
        private Roles GetCurrentRole()
        {
            if (User.IsInRole(nameof(Roles.Admin)))
                return Roles.Admin;

            if (User.IsInRole(nameof(Roles.Librarian)))
                return Roles.Librarian;

            return Roles.User;
        }
    }
}
