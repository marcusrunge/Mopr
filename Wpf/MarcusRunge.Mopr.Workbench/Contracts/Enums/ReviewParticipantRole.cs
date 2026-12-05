using MarcusRunge.Mopr.Workbench.Contracts.Properties;
using MarcusRunge.Toolbox.Localization.Core;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Contracts.Enums
{
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    public enum ReviewParticipantRole
    {
        [LocalizedDescription("ReviewParticipantRole_Creator", typeof(Resources))]
        Creator = 0,
        [LocalizedDescription("ReviewParticipantRole_Assignee", typeof(Resources))]
        Assignee = 1,
        [LocalizedDescription("ReviewParticipantRole_Contributor", typeof(Resources))]
        Contributor = 2
    }
}
