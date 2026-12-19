using FluentAssertions;
using LibraryMS.Core.Application.Dtos.Email;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Application.Services;
using LibraryMS.Core.Domain.Common.Enum;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LibraryMS.Tests.UnitTests.Services
{
    public class BorrowingNotificationServiceTest
    {
        private readonly Mock<IEmailService> _emailServiceMock;
        private readonly Mock<IEmailTemplateService> _emailTemplateServiceMock;
        private readonly Mock<IConfiguration> _configurationMock;
        private readonly BorrowingNotificationService _service;

        public BorrowingNotificationServiceTest()
        {
            _emailServiceMock = new Mock<IEmailService>();
            _emailTemplateServiceMock = new Mock<IEmailTemplateService>();
            _configurationMock = new Mock<IConfiguration>();
            _configurationMock.Setup(c => c["Frontend:Url"]).Returns("https://library.example.com/");

            _emailTemplateServiceMock
                .Setup(t => t.Render(It.IsAny<string>(), It.IsAny<Dictionary<string, string>>()))
                .Returns("rendered body");

            _service = new BorrowingNotificationService(
                _emailServiceMock.Object,
                _emailTemplateServiceMock.Object,
                _configurationMock.Object,
                NullLogger<BorrowingNotificationService>.Instance);
        }

        private static UserDto CreateMember() => new()
        {
            Id = "user-1",
            Name = "Ada <Lovelace>",
            LastName = "Lovelace",
            Email = "ada@example.com",
            UniversityId = "U-1",
            ProfileImageUrl = "",
            Role = Roles.User,
            Status = UserStatus.Approved
        };

        [Fact]
        public async Task SendRequestApprovedAsync_Should_Render_Branded_Template_With_Deadline_And_Home_Link()
        {
            var capturedValues = new Dictionary<string, string>();
            _emailTemplateServiceMock
                .Setup(t => t.Render("BorrowingRequestApproved.html", It.IsAny<Dictionary<string, string>>()))
                .Callback<string, Dictionary<string, string>>((_, values) => capturedValues = values)
                .Returns("rendered body");

            EmailRequestDto? sent = null;
            _emailServiceMock
                .Setup(e => e.SendAsync(It.IsAny<EmailRequestDto>()))
                .Callback<EmailRequestDto>(dto => sent = dto)
                .Returns(Task.CompletedTask);

            var deadline = new DateTime(2026, 12, 16, 14, 30, 0, DateTimeKind.Utc);

            await _service.SendRequestApprovedAsync(CreateMember(), "Clean <Code>", deadline);

            sent.Should().NotBeNull();
            sent!.To.Should().Be("ada@example.com");
            sent.Subject.Should().Be("Your book is ready for pickup");
            capturedValues["Name"].Should().Be("Ada &lt;Lovelace&gt;");
            capturedValues["BookTitle"].Should().Be("Clean &lt;Code&gt;");
            capturedValues["PickupDeadline"].Should().Be("16 Dec 2026, 14:30 UTC");
            capturedValues["ActionUrl"].Should().Be("https://library.example.com/");
        }

        [Fact]
        public async Task SendRequestRejectedAsync_Should_Html_Encode_Rejection_Reason()
        {
            Dictionary<string, string>? capturedValues = null;
            _emailTemplateServiceMock
                .Setup(t => t.Render("BorrowingRequestRejected.html", It.IsAny<Dictionary<string, string>>()))
                .Callback<string, Dictionary<string, string>>((_, values) => capturedValues = values)
                .Returns("rendered body");

            await _service.SendRequestRejectedAsync(
                CreateMember(),
                "Clean Code",
                "No copies <available> & waitlist full");

            capturedValues.Should().NotBeNull();
            capturedValues!["RejectionReason"].Should().Be("No copies &lt;available&gt; &amp; waitlist full");
            capturedValues["ActionUrl"].Should().Be("https://library.example.com/");
        }

        [Fact]
        public async Task SendLoanReturnedAsync_Should_Use_Home_Link_And_Not_Throw_On_Failure()
        {
            _emailServiceMock
                .Setup(e => e.SendAsync(It.IsAny<EmailRequestDto>()))
                .ThrowsAsync(new InvalidOperationException("SMTP down"));

            Func<Task> act = () => _service.SendLoanReturnedAsync(
                CreateMember(),
                "Clean Code",
                new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc),
                "BR-20261216-abc");

            await act.Should().NotThrowAsync();

            _emailTemplateServiceMock.Verify(
                t => t.Render(
                    "LoanReturned.html",
                    It.Is<Dictionary<string, string>>(values =>
                        values["ActionUrl"] == "https://library.example.com/" &&
                        values["ReceiptId"] == "BR-20261216-abc")),
                Times.Once);
        }

        [Fact]
        public async Task SendRequestExpiredAsync_Should_Skip_When_Member_Has_No_Email()
        {
            var member = CreateMember();
            member.Email = "";

            await _service.SendRequestExpiredAsync(member, "Clean Code", DateTime.UtcNow);

            _emailServiceMock.Verify(e => e.SendAsync(It.IsAny<EmailRequestDto>()), Times.Never);
        }
    }
}
