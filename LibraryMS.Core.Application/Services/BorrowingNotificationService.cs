using LibraryMS.Core.Application.Dtos.Email;
using LibraryMS.Core.Application.Dtos.User;
using LibraryMS.Core.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net;

namespace LibraryMS.Core.Application.Services
{
    public class BorrowingNotificationService : IBorrowingNotificationService
    {
        private const string RequestApprovedTemplate = "BorrowingRequestApproved.html";
        private const string RequestRejectedTemplate = "BorrowingRequestRejected.html";
        private const string RequestExpiredTemplate = "BorrowingRequestExpired.html";
        private const string LoanCheckedOutTemplate = "LoanCheckedOut.html";
        private const string LoanReturnedTemplate = "LoanReturned.html";

        private readonly IEmailService _emailService;
        private readonly IEmailTemplateService _emailTemplateService;
        private readonly ILogger<BorrowingNotificationService> _logger;
        private readonly string _frontendUrl;

        public BorrowingNotificationService(
            IEmailService emailService,
            IEmailTemplateService emailTemplateService,
            IConfiguration configuration,
            ILogger<BorrowingNotificationService> logger)
        {
            _emailService = emailService;
            _emailTemplateService = emailTemplateService;
            _logger = logger;
            _frontendUrl = configuration["Frontend:Url"]?.TrimEnd('/') ?? string.Empty;
        }

        public Task SendRequestApprovedAsync(
            UserDto member,
            string bookTitle,
            DateTime pickupExpiresAt)
        {
            return SendAsync(
                member,
                "Your book is ready for pickup",
                RequestApprovedTemplate,
                new Dictionary<string, string>
                {
                    ["Name"] = Encode(member.Name),
                    ["BookTitle"] = Encode(bookTitle),
                    ["PickupDeadline"] = Encode(FormatUtc(pickupExpiresAt)),
                    ["ActionUrl"] = Encode(HomeUrl)
                });
        }

        public Task SendRequestRejectedAsync(
            UserDto member,
            string bookTitle,
            string? rejectionReason)
        {
            var reason = string.IsNullOrWhiteSpace(rejectionReason)
                ? "No reason was provided."
                : rejectionReason;

            return SendAsync(
                member,
                "Update on your borrowing request",
                RequestRejectedTemplate,
                new Dictionary<string, string>
                {
                    ["Name"] = Encode(member.Name),
                    ["BookTitle"] = Encode(bookTitle),
                    ["RejectionReason"] = Encode(reason),
                    ["ActionUrl"] = Encode(HomeUrl)
                });
        }

        public Task SendRequestExpiredAsync(
            UserDto member,
            string bookTitle,
            DateTime? pickupExpiresAt)
        {
            return SendAsync(
                member,
                "Your pickup window has expired",
                RequestExpiredTemplate,
                new Dictionary<string, string>
                {
                    ["Name"] = Encode(member.Name),
                    ["BookTitle"] = Encode(bookTitle),
                    ["PickupDeadline"] = Encode(FormatUtc(pickupExpiresAt)),
                    ["ActionUrl"] = Encode(HomeUrl)
                });
        }

        public Task SendLoanCheckedOutAsync(
            UserDto member,
            string bookTitle,
            DateTime dueDate,
            string receiptId)
        {
            return SendAsync(
                member,
                "Your book has been checked out",
                LoanCheckedOutTemplate,
                new Dictionary<string, string>
                {
                    ["Name"] = Encode(member.Name),
                    ["BookTitle"] = Encode(bookTitle),
                    ["DueDate"] = Encode(FormatUtc(dueDate)),
                    ["ReceiptId"] = Encode(receiptId),
                    ["ActionUrl"] = Encode(HomeUrl)
                });
        }

        public Task SendLoanReturnedAsync(
            UserDto member,
            string bookTitle,
            DateTime returnDate,
            string receiptId)
        {
            return SendAsync(
                member,
                "Return confirmed",
                LoanReturnedTemplate,
                new Dictionary<string, string>
                {
                    ["Name"] = Encode(member.Name),
                    ["BookTitle"] = Encode(bookTitle),
                    ["ReturnDate"] = Encode(FormatUtc(returnDate)),
                    ["ReceiptId"] = Encode(receiptId),
                    ["ActionUrl"] = Encode(HomeUrl)
                });
        }

        private async Task SendAsync(
            UserDto member,
            string subject,
            string templateName,
            Dictionary<string, string> values)
        {
            if (string.IsNullOrWhiteSpace(member.Email))
            {
                _logger.LogWarning(
                    "Skipping {TemplateName} email for member {MemberId} because no email address is available.",
                    templateName,
                    member.Id);
                return;
            }

            if (string.IsNullOrWhiteSpace(_frontendUrl))
            {
                _logger.LogWarning(
                    "Skipping {TemplateName} email for member {MemberId} because Frontend:Url is not configured.",
                    templateName,
                    member.Id);
                return;
            }

            try
            {
                var body = _emailTemplateService.Render(templateName, values);

                await _emailService.SendAsync(new EmailRequestDto
                {
                    To = member.Email,
                    Subject = subject,
                    HtmlBody = body
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send {TemplateName} email to member {MemberId}.",
                    templateName,
                    member.Id);
            }
        }

        private string HomeUrl => $"{_frontendUrl}/";

        private static string FormatUtc(DateTime? value)
            => value.HasValue
                ? value.Value.ToUniversalTime().ToString("d MMM yyyy, HH:mm 'UTC'", CultureInfo.InvariantCulture)
                : "Not available";

        private static string Encode(string? value)
            => WebUtility.HtmlEncode(value ?? string.Empty);
    }
}
