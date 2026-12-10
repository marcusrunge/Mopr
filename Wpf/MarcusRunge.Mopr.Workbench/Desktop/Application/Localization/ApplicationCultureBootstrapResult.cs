using System;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Application.Localization;

internal sealed record ApplicationCultureBootstrapResult(CultureInfo Culture, Exception? LoadException);
