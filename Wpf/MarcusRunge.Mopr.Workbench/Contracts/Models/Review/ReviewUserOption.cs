namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    public sealed record ReviewUserOption
    {
        public string DisplayName { get; set; } = string.Empty;
        public int UserId { get; set; }
    }
}
