using MarcusRunge.Mopr.Workbench.Services.Review.Properties;
using MarcusRunge.Toolbox.Localization.Core;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Enums
{
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    public enum ReviewPriority
    {
        [LocalizedDescription("ReviewPriority_Normal", typeof(Resources))]
        Normal = 0,
        [LocalizedDescription("ReviewPriority_High", typeof(Resources))]
        High = 1,
        [LocalizedDescription("ReviewPriority_Urgent", typeof(Resources))]
        Urgent = 2
    }
}
