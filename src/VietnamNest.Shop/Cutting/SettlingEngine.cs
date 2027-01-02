using System.Diagnostics;
using OpenNest.Engine.Jobs;

namespace VietnamNest.Shop.Cutting;

/// <summary>
/// Ends another engine's search once its layouts stop getting better: after the settle time, or half
/// the time the last better layout took when that is longer. Returns the last layout that passes the
/// layout check.
/// </summary>
internal sealed class SettlingEngine(INestingEngine inner, TimeSpan settleTime) : INestingEngine
{
    public NestJobResult Solve(NestJob job, IProgress<NestJobProgress>? progress = null,
        CancellationToken token = default)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var plans = new PlanWatch(progress, stop, settleTime);
        try
        {
            return inner.Solve(job, plans, stop.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return plans.LastValid(job) ?? throw new TimeoutException("No valid layout was found.");
        }
    }

    private sealed class PlanWatch(IProgress<NestJobProgress>? outer, CancellationTokenSource stop, TimeSpan settleTime)
        : IProgress<NestJobProgress>
    {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly List<NestJobResult> plans = [];

        public void Report(NestJobProgress value)
        {
            if (value is { Stage: NestJobStage.PlanImproved, Plan: { } plan })
            {
                plans.Add(plan);
                var patience = clock.Elapsed / 2;
                stop.CancelAfter(patience > settleTime ? patience : settleTime);
            }
            outer?.Report(value);
        }

        public NestJobResult? LastValid(NestJob job) =>
            plans.AsEnumerable().Reverse().FirstOrDefault(plan => NestLayoutCheck.Violations(job, plan).Count == 0);
    }
}
