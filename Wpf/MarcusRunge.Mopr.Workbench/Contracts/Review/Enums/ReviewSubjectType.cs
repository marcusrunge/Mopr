using MarcusRunge.Mopr.Workbench.Contracts.Properties;
using MarcusRunge.Toolbox.Localization.Core;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Contracts.Review.Enums
{
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    public enum ReviewSubjectType
    {
        [LocalizedDescription("ReviewSubjectType_Measurement", typeof(Resources))]
        Measurement = 0
    }
}
