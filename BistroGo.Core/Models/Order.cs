using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BistroGo.Core.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace BistroGo.Core.Models
{
    /// <summary>
    /// An order. While IsFinalized is false this row IS the shopping cart.
    /// When the customer checks out: IsFinalized = true, FinalizedAt, StatusId,
    /// PickupSlotId and ConfirmationCode all get set.
    /// Orders are archived (IsArchived = true), not deleted, once they're done.
    /// </summary>
    [Table("Orders")]
    [Index(nameof(GuestToken), IsUnique = true)]
    [Index(nameof(ConfirmationCode), IsUnique = true)]
    [Index(nameof(UserId), nameof(IsFinalized))]       // fast "find my open cart" lookup
    public class Order
    {
        [Key]
        public int Id { get; set; }

        // Owner: a logged-in user (UserId) OR a guest (Guest* fields)
        // FK -> AspNetUsers.Id, wired up in the DbContext (step 3)
        [MaxLength(450)]
        public string? UserId { get; set; }

        [MaxLength(100)]
        public string? GuestName { get; set; }

        [MaxLength(20)]
        public string? GuestPhone { get; set; }

        [MaxLength(256), EmailAddress]
        public string? GuestEmail { get; set; }

        // Random, unguessable id stored in a guest's browser cookie so we can find
        // their cart again (UserId is NULL for every guest, so it can't do that job).
        // Null for logged-in users' orders.
        public Guid? GuestToken { get; set; }

        [ForeignKey(nameof(PickupSlot))]
        public int? PickupSlotId { get; set; }

        [DeleteBehavior(DeleteBehavior.Restrict)]
        public PickupTimeSlot? PickupSlot { get; set; }

        [ForeignKey(nameof(Status))]
        public int? StatusId { get; set; }

        [DeleteBehavior(DeleteBehavior.Restrict)]
        public OrderStatus? Status { get; set; }

        public bool IsFinalized { get; set; }

        [Precision(10, 2)]
        public decimal Subtotal { get; set; }

        /// <summary>
        /// The discount amount removed from the subtotal for employee discount.
        /// This is calculated based on the user's role and is NOT persisted to the database.
        /// Formula: DiscountAmount = Subtotal * 0.2 (for 20% discount)
        /// </summary>
        [NotMapped]
        public decimal DiscountAmount { get; set; } = 0m;

        [Precision(10, 2)]
        public decimal Tax { get; set; }

        [Precision(10, 2)]
        public decimal Total { get; set; }

        [MaxLength(12)]
        public string? ConfirmationCode { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? FinalizedAt { get; set; }

        /// <summary>
        /// Converts the UTC-stored CreatedAt timestamp to local time for user-facing display.
        /// Handles DateTimeKind.Utc, DateTimeKind.Local, and DateTimeKind.Unspecified (from SQLite).
        /// </summary>
        [NotMapped]
        public DateTime LocalCreatedAt => RestaurantTimeProvider.ConvertToZone(CreatedAt);

        /// <summary>
        /// Converts the UTC-stored FinalizedAt timestamp to local time for user-facing display.
        /// Handles DateTimeKind.Utc, DateTimeKind.Local, and DateTimeKind.Unspecified (from SQLite).
        /// </summary>
        [NotMapped]
        public DateTime? LocalFinalizedAt => FinalizedAt.HasValue
            ? RestaurantTimeProvider.ConvertToZone(FinalizedAt.Value)
            : null;

        /// <summary>
        /// Converts the UTC-stored timestamp (FinalizedAt ?? CreatedAt) to local time for user-facing display.
        /// Handles DateTimeKind.Utc, DateTimeKind.Local, and DateTimeKind.Unspecified (from SQLite).
        /// </summary>
        [NotMapped]
        public DateTime LocalPlacedAt => LocalFinalizedAt ?? LocalCreatedAt;

        /// <summary>
        /// Converts the UTC-stored placed timestamp (FinalizedAt ?? CreatedAt) into
        /// <paramref name="timeZone"/> (or <see cref="TimeZoneInfo.Local"/> when omitted).
        /// </summary>
        public DateTime GetLocalPlacedAt(TimeZoneInfo? timeZone = null) =>
            RestaurantTimeProvider.ConvertToZone(FinalizedAt ?? CreatedAt, timeZone);

        // Soft delete: archived orders are hidden from the live kitchen queue
        // but stay in the database so kitchen staff can review past orders.
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }

        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}
