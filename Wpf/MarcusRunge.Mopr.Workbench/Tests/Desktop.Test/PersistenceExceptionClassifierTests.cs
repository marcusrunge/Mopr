using MarcusRunge.Mopr.Workbench.Diagnostics;
using System;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test
{
    public sealed class PersistenceExceptionClassifierTests
    {
        [Fact]
        public void Classify_WhenOperationIsPresent_ReturnsOperationFailureWithoutLeakingMessage()
        {
            var exception = new InvalidOperationException("SQL table and connection details");
            exception.Data[PersistenceExceptionClassifier.OperationKey] = "Review.Update";
            PersistenceFailureClassification result = PersistenceExceptionClassifier.Classify(exception, "Unknown");
            Assert.Equal("Review.Update", result.Operation);
            Assert.Equal(PersistenceFailureSeverity.OperationFailure, result.Severity);
            Assert.DoesNotContain("SQL", result.Operation, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Classify_WhenOperationIsMissing_UsesFallback()
        {
            PersistenceFailureClassification result = PersistenceExceptionClassifier.Classify(new InvalidOperationException(), "Persistence operation");
            Assert.Equal("Persistence operation", result.Operation);
            Assert.Equal(PersistenceFailureSeverity.OperationFailure, result.Severity);
        }

        [Fact]
        public void Classify_WhenInfrastructureFailureIsNested_ReturnsInfrastructureFailure()
        {
            var exception = new InvalidOperationException("Wrapper", new TimeoutException("Database timeout"));
            PersistenceFailureClassification result = PersistenceExceptionClassifier.Classify(exception, "Persistence operation");
            Assert.Equal(PersistenceFailureSeverity.InfrastructureFailure, result.Severity);
        }

        [Fact]
        public void Classify_WhenOrdinaryAggregateExceptionOccurs_DoesNotRequireMirasAction()
        {
            var exception = new AggregateException(new InvalidOperationException("One"), new ArgumentException("Two"));
            PersistenceFailureClassification result = PersistenceExceptionClassifier.Classify(exception, "Persistence operation");
            Assert.Equal(PersistenceFailureSeverity.OperationFailure, result.Severity);
        }

        [Fact]
        public void Classify_WhenRollbackFailureMarkerIsNested_ReturnsConsistencyUncertain()
        {
            var rollbackFailure = new AggregateException(new InvalidOperationException("Save"), new InvalidOperationException("Rollback"));
            rollbackFailure.Data[PersistenceExceptionClassifier.ConsistencyUncertainKey] = true;
            var exception = new InvalidOperationException("Wrapper", rollbackFailure);
            PersistenceFailureClassification result = PersistenceExceptionClassifier.Classify(exception, "Persistence operation");
            Assert.Equal(PersistenceFailureSeverity.ConsistencyUncertain, result.Severity);
        }
    }
}
