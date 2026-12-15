#if NET10_0_OR_GREATER
#nullable enable
using System;
using System.Diagnostics;

namespace PetaPoco.Internal
{
    // Never attach SQL, connection strings, exception messages or parameter values.
    internal struct CommandTrace : IDisposable
    {
        private static readonly ActivitySource Source = new ActivitySource("BBFH.PetaPoco");
        private readonly Activity? _activity;
        private bool _completed;

        private CommandTrace(Activity? activity)
        {
            _activity = activity;
            _completed = false;
        }

        public static CommandTrace Start() =>
            new CommandTrace(Source.StartActivity("PetaPoco.command", ActivityKind.Client));

        public static CommandTrace StartBulk(bool update, bool upsert) =>
            new CommandTrace(Source.StartActivity(upsert ? "PetaPoco.bulk_upsert" : update ? "PetaPoco.bulk_update" : "PetaPoco.bulk_insert", ActivityKind.Internal));

        public void Complete() => _completed = true;

        public void Dispose()
        {
            if (!_completed)
                _activity?.SetStatus(ActivityStatusCode.Error);
            _activity?.Dispose();
        }
    }
}
#endif
