namespace MarcusRunge.Mopr.Workbench.Core
{
    /// <summary>
    /// Defines application-wide Prism navigation targets.
    /// </summary>
    public static class NavigationNames
    {
        /// <summary>
        /// Navigation target for the IdentityBlocked view.
        /// </summary>
        public const string IdentityBlocked = nameof(IdentityBlocked);

        /// <summary>
        /// Navigation target for the IdentityProvisioning view.
        /// </summary>
        public const string IdentityProvisioning = nameof(IdentityProvisioning);

        /// <summary>
        /// Navigation target for the IdentityUnavailable view.
        /// </summary>
        public const string IdentityUnavailable = nameof(IdentityUnavailable);

        public const string DatabaseUpdateRequired = nameof(DatabaseUpdateRequired);

        public const string StartupInitializationFailed = nameof(StartupInitializationFailed);

        /// <summary>
        /// Navigation target for the Imaging view.
        /// </summary>
        public const string Imaging = nameof(Imaging);

        /// <summary>
        /// Navigation target for a protected startup state that requires a MIRAS action.
        /// </summary>
        public const string MirasActionRequired = nameof(MirasActionRequired);

        /// <summary>
        /// Navigation target for the Setup view.
        /// </summary>
        public const string Setup = nameof(Setup);
    }
}