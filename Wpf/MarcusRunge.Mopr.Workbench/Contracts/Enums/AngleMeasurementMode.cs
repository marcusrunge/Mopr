using MarcusRunge.Mopr.Workbench.Contracts.Properties;
using MarcusRunge.Toolbox.Localization.Core;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Contracts.Enums
{
    /// <summary>
    /// Defines whether an angle measurement displays its inner or reflex angle.
    /// </summary>
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    public enum AngleMeasurementMode
    {
        /// <summary>
        /// Displays the angle between 0 and 180 degrees.
        /// </summary>
        [LocalizedDescription("AngleMeasurementMode_Inner", typeof(Resources))]
        Inner = 0,

        /// <summary>
        /// Displays the complementary angle between 180 and 360 degrees.
        /// </summary>
        [LocalizedDescription("AngleMeasurementMode_Reflex", typeof(Resources))]
        Reflex = 1
    }
}
