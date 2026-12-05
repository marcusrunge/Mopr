using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    public sealed record ReviewParticipant : ReviewData
    {
        public DateTime AddedAtUtc { get; set; }
        public int AddedByUserId { get; set; }
        public bool IncludeInMyReviews { get; set; }
        public ReviewParticipantRole Role { get; set; }
        public int UserId { get; set; }
    }
}
