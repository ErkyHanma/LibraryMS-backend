using Asp.Versioning;
using LibraryMS.Core.Application.Dtos.StaffInvitation;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryMS.WebApi.Controllers.v1
{
    [ApiVersion("1.0")]
    [Authorize(Roles = $"{nameof(Roles.Admin)}")]
    public class StaffInvitationsController : BaseController
    {
        private readonly IStaffInvitationService _staffInvitationService;

        public StaffInvitationsController(IStaffInvitationService staffInvitationService)
        {
            _staffInvitationService = staffInvitationService;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll()
        {
            return Ok(await _staffInvitationService.GetAllAsync());
        }

        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Create([FromBody] CreateStaffInvitationDto dto)
        {
            var actorUserId = CurrentUserId;
            if (string.IsNullOrEmpty(actorUserId))
                return Unauthorized();

            var invitation = await _staffInvitationService.CreateAsync(dto, actorUserId);
            return StatusCode(StatusCodes.Status201Created, invitation);
        }

        [HttpPost("{invitationId:guid}/resend")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Resend(Guid invitationId)
        {
            var actorUserId = CurrentUserId;
            if (string.IsNullOrEmpty(actorUserId))
                return Unauthorized();

            return Ok(await _staffInvitationService.ResendAsync(invitationId, actorUserId));
        }

        [HttpPost("{invitationId:guid}/revoke")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Revoke(Guid invitationId)
        {
            var actorUserId = CurrentUserId;
            if (string.IsNullOrEmpty(actorUserId))
                return Unauthorized();

            await _staffInvitationService.RevokeAsync(invitationId, actorUserId);
            return NoContent();
        }
    }
}
