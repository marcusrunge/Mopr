using MarcusRunge.Mopr.Workbench.Services.Review.Properties;
using MarcusRunge.Toolbox.Localization.Core;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Enums
{
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    public enum ReviewSubjectType
    {
        [LocalizedDescription("ReviewSubjectType_Measurement", typeof(Resources))]
        Measurement = 0
    }
}
