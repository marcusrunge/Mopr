using MarcusRunge.Mopr.Workbench.Contracts.Properties;
using MarcusRunge.Toolbox.Localization.Core;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Contracts.Enums
{
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    public enum ReviewEventType
    {
        [LocalizedDescription("ReviewEventType_Created", typeof(Resources))]
        Created = 0,
        [LocalizedDescription("ReviewEventType_CommentAdded", typeof(Resources))]
        CommentAdded = 1,
        [LocalizedDescription("ReviewEventType_AssigneeChanged", typeof(Resources))]
        AssigneeChanged = 2,
        [LocalizedDescription("ReviewEventType_PriorityChanged", typeof(Resources))]
        PriorityChanged = 3,
        [LocalizedDescription("ReviewEventType_ResponseRequested", typeof(Resources))]
        ResponseRequested = 4,
        [LocalizedDescription("ReviewEventType_ResponseDueDateChanged", typeof(Resources))]
        ResponseDueDateChanged = 5,
        [LocalizedDescription("ReviewEventType_StateChanged", typeof(Resources))]
        StateChanged = 6,
        [LocalizedDescription("ReviewEventType_FollowingEnabled", typeof(Resources))]
        FollowingEnabled = 7,
        [LocalizedDescription("ReviewEventType_FollowingDisabled", typeof(Resources))]
        FollowingDisabled = 8,
        [LocalizedDescription("ReviewEventType_Updated", typeof(Resources))]
        Updated = 9
    }
}
