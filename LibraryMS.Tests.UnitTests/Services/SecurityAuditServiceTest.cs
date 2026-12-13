using FluentAssertions;
using LibraryMS.Infrastructure.Identity.Contexts;
using LibraryMS.Infrastructure.Identity.Services;
using Microsoft.EntityFrameworkCore;

namespace LibraryMS.Tests.UnitTests.Services
{
    public class SecurityAuditServiceTest
    {
        [Fact]
        public async Task GetAllAsync_Should_Return_Audit_Events_Newest_First()
        {
            var options = new DbContextOptionsBuilder<IdentityContext>()
                .UseInMemoryDatabase($"SecurityAuditTest_{Guid.NewGuid()}")
                .Options;

            await using var context = new IdentityContext(options);
            var service = new SecurityAuditService(context);

            await service.RecordAsync("admin-1", "user-1", "StaffInvitationCreated");
            await service.RecordAsync("user-1", "user-1", "StaffInvitationAccepted");

            var result = await service.GetAllAsync();

            result.Data.Should().HaveCount(2);
            var actions = result.Data.Select(eventItem => eventItem.Action).ToArray();
            actions.Should().Contain("StaffInvitationCreated").And.Contain("StaffInvitationAccepted");
            result.Data.Should().ContainSingle(eventItem => eventItem.ActorName == "user-1");
            result.Meta.Total.Should().Be(2);
        }
    }
}
