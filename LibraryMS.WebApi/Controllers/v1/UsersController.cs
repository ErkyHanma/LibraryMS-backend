using Asp.Versioning;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryMS.WebApi.Controllers.v1
{
    [ApiVersion("1.0")]
    public class UsersController : BaseController
    {
        private readonly IUserService _userService;

        public UsersController(IUserService userService)
        {
            _userService = userService;
        }

        // GET
        [HttpGet]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserListDto))]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAllUsers(
            [FromQuery] string? search,
            [FromQuery] string? status,
            [FromQuery] string? order,
            [FromQuery] int page,
            [FromQuery] int limit
            )
        {
            if (User.IsInRole(nameof(Roles.Librarian)))
            {
                var circulationMembers = await _userService.GetCirculationMembersAsync(search, page, limit);
                return Ok(circulationMembers);
            }

            var users = await _userService.GetAllWithBorrowBookAsync(search, status, order, page, limit);
            return Ok(users);
        }


        // GET
        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserDto))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetUserById(string id)
        {
            var user = await _userService.GetById(id);

            if (user == null)
                return NotFound();

            return Ok(user);
        }

        // GET
        [HttpGet("{id}/profile")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.User)}, {nameof(Roles.Demo)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserProfileDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetUserProfileById(string id)
        {
            var currentUserId = CurrentUserId;

            if (string.IsNullOrEmpty(currentUserId))
                return Unauthorized();

            var isAdmin = User.IsInRole(nameof(Roles.Admin));
            var user = await _userService.GetProfileById(id, currentUserId, isAdmin);

            if (user == null)
                return NotFound();

            return Ok(user);
        }

        // PUT
        [HttpPut("{id}/profile")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.User)}")]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> EditUser(string id, [FromForm] EditUserDto dto)
        {
            var currentUserId = CurrentUserId;

            if (string.IsNullOrEmpty(currentUserId))
                return Unauthorized();

            var isAdmin = User.IsInRole(nameof(Roles.Admin));
            var user = await _userService.EditUserAsync(id, dto, currentUserId, isAdmin);

            if (user == null)
                return BadRequest("Failed to edit user.");

            return Ok(user);
        }

        // PATCH
        [HttpPatch("{id}/role")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> ChangeUserRole(string id, [FromBody] ChangeRoleDto dto)
        {
            var actorUserId = CurrentUserId;
            if (string.IsNullOrEmpty(actorUserId))
                return Unauthorized();

            if (!Enum.TryParse<Roles>(dto.Role, ignoreCase: true, out var roleEnum))
            {
                return BadRequest(new { message = $"Invalid role '{dto.Role}'" });
            }

            var success = await _userService.ChangeRole(id, roleEnum, actorUserId);
            if (!success)
                return NotFound($"User with ID {id} not found");

            return Ok("User role updated successfully");
        }


        // PATCH
        [HttpPatch("{id}/change-status")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> ChangeStatus(string id, [FromBody] ChangeStatusDto dto)
        {
            var actorUserId = CurrentUserId;
            if (string.IsNullOrEmpty(actorUserId))
                return Unauthorized();

            if (!Enum.TryParse<UserStatus>(dto.Status, ignoreCase: true, out var statusEnum))
            {
                return BadRequest($"Invalid status {dto.Status}");
            }

            var success = await _userService.ChangeStatus(id, statusEnum, actorUserId);
            if (!success)
                return NotFound($"User with ID {id} not found");

            return Ok("User status change successfully");
        }



    }
}
