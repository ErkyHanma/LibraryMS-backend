using Asp.Versioning;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryMS.WebApi.Controllers.v1
{
    [ApiVersion("1.0")]
    [Authorize(Roles = $"{nameof(Roles.Admin)}")]
    public class SecurityAuditController : BaseController
    {
        private readonly ISecurityAuditService _securityAuditService;

        public SecurityAuditController(ISecurityAuditService securityAuditService)
        {
            _securityAuditService = securityAuditService;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int limit = 25)
        {
            return Ok(await _securityAuditService.GetAllAsync(page, limit));
        }
    }
}
