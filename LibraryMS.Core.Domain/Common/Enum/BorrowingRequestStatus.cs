using System.Text.Json.Serialization;

namespace LibraryMS.Core.Domain.Common.Enum
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum BorrowingRequestStatus
    {
        Pending = 1,
        Approved = 2,
        Rejected = 3,
        Cancelled = 4,
        Expired = 5,
        Fulfilled = 6
    }
}
