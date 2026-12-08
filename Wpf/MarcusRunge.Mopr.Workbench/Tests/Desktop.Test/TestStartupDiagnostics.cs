using MarcusRunge.Mopr.Workbench.Application.Diagnostics;
using System;
using System.Collections.Generic;
using System.Threading;

namespace MarcusRunge.Mopr.Workbench.Test
{
    internal sealed class TestStartupDiagnostics : IStartupDiagnostics
    {
        private readonly Lock _synchronization = new();
        private readonly List<string> _warnings = [];
        private readonly List<(string Message, Exception Exception)> _errors = [];

        internal IReadOnlyList<string> Warnings
        {
            get
            {
                lock (_synchronization)
                {
                    return [.. _warnings];
                }
            }
        }

        internal IReadOnlyList<(string Message, Exception Exception)> Errors
        {
            get
            {
                lock (_synchronization)
                {
                    return [.. _errors];
                }
            }
        }

        public void WriteInformation(string message)
        {
            // Information entries are not relevant to these tests.
        }

        public void WriteWarning(string message)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(message);

            lock (_synchronization)
            {
                _warnings.Add(message);
            }
        }

        public void WriteError(string message, Exception exception)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(message);
            ArgumentNullException.ThrowIfNull(exception);

            lock (_synchronization)
            {
                _errors.Add((message, exception));
            }
        }
    }
}