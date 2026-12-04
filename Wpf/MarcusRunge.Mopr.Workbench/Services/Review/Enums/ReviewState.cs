using MarcusRunge.Mopr.Workbench.Services.Review.Properties;
using MarcusRunge.Toolbox.Localization.Core;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Enums
{
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    public enum ReviewState
    {
        [LocalizedDescription("ReviewState_Open", typeof(Resources))]
        Open = 0,
        [LocalizedDescription("ReviewState_InProgress", typeof(Resources))]
        InProgress = 1,
        [LocalizedDescription("ReviewState_Resolved", typeof(Resources))]
        Resolved = 2,
        [LocalizedDescription("ReviewState_Closed", typeof(Resources))]
        Closed = 3
    }
}
