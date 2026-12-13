using Asp.Versioning;
using LibraryMS.Core.Application.Dtos.BorrowingRequest;
using LibraryMS.Core.Application.Dtos.BorrowRecord;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryMS.WebApi.Controllers.v1
{
    [ApiVersion("1.0")]
    public class BorrowingRequestsController : BaseController
    {
        private readonly IBorrowingRequestService _borrowingRequestService;

        public BorrowingRequestsController(IBorrowingRequestService borrowingRequestService)
        {
            _borrowingRequestService = borrowingRequestService;
        }

        [HttpGet]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowingRequestDto))]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? search,
            [FromQuery] string? status,
            [FromQuery] string? order,
            [FromQuery] int page,
            [FromQuery] int limit)
        {
            var result = await _borrowingRequestService.GetAllAsync(
                search,
                status,
                order,
                page,
                limit,
                GetCurrentRole());
            return Ok(result);
        }

        [HttpGet("my")]
        [Authorize(Roles = $"{nameof(Roles.User)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowingRequestDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetMine(
            [FromQuery] string? search,
            [FromQuery] string? status,
            [FromQuery] string? order,
            [FromQuery] int page,
            [FromQuery] int limit)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.GetMineAsync(userId, search, status, order, page, limit);
            return Ok(result);
        }

        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}, {nameof(Roles.User)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowingRequestDto))]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetById(int id)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.GetByIdAsync(id, userId, GetCurrentRole());

            if (result == null)
                return NotFound($"Borrowing request with ID {id} not found");

            return Ok(result);
        }

        [HttpPost]
        [Authorize(Roles = $"{nameof(Roles.User)}")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(BorrowingRequestDto))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Create([FromBody] CreateBorrowingRequestDto dto)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.CreateAsync(dto, userId);
            return StatusCode(StatusCodes.Status201Created, result);
        }

        [HttpPatch("{id}/approve")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowingRequestDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Approve(int id)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.ApproveAsync(id, userId, GetCurrentRole());
            return Ok(result);
        }

        [HttpPatch("{id}/reject")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowingRequestDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Reject(int id, [FromBody] RejectBorrowingRequestDto dto)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.RejectAsync(id, userId, dto, GetCurrentRole());
            return Ok(result);
        }

        [HttpPatch("{id}/cancel")]
        [Authorize(Roles = $"{nameof(Roles.User)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BorrowingRequestDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Cancel(int id)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.CancelAsync(id, userId);
            return Ok(result);
        }

        [HttpGet("{id}/pickup-pass")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}, {nameof(Roles.User)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PickupPassDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetPickupPass(int id)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.GetPickupPassAsync(id, userId, GetCurrentRole());
            return Ok(result);
        }

        [HttpPost("checkout")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(BorrowRecordDto))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Checkout([FromBody] CheckoutPickupPassDto dto)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _borrowingRequestService.CheckoutAsync(dto, userId);
            return StatusCode(StatusCodes.Status201Created, result);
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
