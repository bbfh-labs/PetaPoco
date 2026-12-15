using System.Diagnostics;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class DiagnosticChecks
{
    public static async Task Run(string cs)
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "BBFH.PetaPoco",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add
        };
        ActivitySource.AddActivityListener(listener);
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        db.ExecuteScalar<string>("SELECT @0", "private input");
        try
        {
            await db.ExecuteAsync("SELECT 1/0");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.DivisionByZero) { }
        if (spans.Count != 2 || spans[0].Status != ActivityStatusCode.Unset ||
            spans[1].Status != ActivityStatusCode.Error || spans.Any(span =>
                span.DisplayName != "PetaPoco.command" || span.TagObjects.Any() ||
                span.Events.Any() || span.StatusDescription != null))
            throw new InvalidOperationException("Diagnostic status or privacy mismatch");
        Console.WriteLine("PASS opt-in command spans and data minimization");
    }
}
