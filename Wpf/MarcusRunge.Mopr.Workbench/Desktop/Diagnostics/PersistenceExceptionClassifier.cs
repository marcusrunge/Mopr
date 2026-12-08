using System;
using System.ComponentModel;
using System.Data.Common;
using System.IO;
using System.Linq;
using MarcusRunge.Mopr.Workbench.Properties;
using MarcusRunge.Toolbox.Localization.Core;

namespace MarcusRunge.Mopr.Workbench.Diagnostics
{
    [TypeConverter(typeof(EnumDescriptionTypeConverter))]
    internal enum PersistenceFailureSeverity
    {
        [LocalizedDescription("PersistenceFailureSeverity_OperationFailure", typeof(Resources))]
        OperationFailure,

        [LocalizedDescription("PersistenceFailureSeverity_InfrastructureFailure", typeof(Resources))]
        InfrastructureFailure,

        [LocalizedDescription("PersistenceFailureSeverity_ConsistencyUncertain", typeof(Resources))]
        ConsistencyUncertain
    }

    internal sealed record PersistenceFailureClassification(string Operation, PersistenceFailureSeverity Severity);

    internal static class PersistenceExceptionClassifier
    {
        internal const string ConsistencyUncertainKey = "MOPR.Persistence.ConsistencyUncertain";
        internal const string OperationKey = "MOPR.Persistence.Operation";

        internal static PersistenceFailureClassification Classify(Exception exception, string unknownOperation)
        {
            ArgumentNullException.ThrowIfNull(exception);
            ArgumentException.ThrowIfNullOrWhiteSpace(unknownOperation);
            string operation = exception.Data[OperationKey] as string ?? unknownOperation;
            PersistenceFailureSeverity severity = Contains(exception, value => value.Data[ConsistencyUncertainKey] is true)
                ? PersistenceFailureSeverity.ConsistencyUncertain
                : Contains(exception, IsInfrastructureFailure) ? PersistenceFailureSeverity.InfrastructureFailure : PersistenceFailureSeverity.OperationFailure;
            return new PersistenceFailureClassification(operation, severity);
        }

        private static bool Contains(Exception exception, Func<Exception, bool> predicate)
        {
            if (predicate(exception)) return true;
            if (exception is AggregateException aggregateException && aggregateException.InnerExceptions.Any(value => Contains(value, predicate))) return true;
            return exception.InnerException is not null && Contains(exception.InnerException, predicate);
        }

        private static bool IsInfrastructureFailure(Exception exception) => exception is DbException or IOException or TimeoutException or UnauthorizedAccessException;
    }
}
