using System;
using System.Collections.Generic;
using System.Linq;

// Rewards no match presents: a milestone catch-up first, then each ranked season's opening. Each is queued once per launch.
internal sealed class LocalTierRewardCatchUp
{
    private readonly HashSet<string> queued = new HashSet<string>(StringComparer.Ordinal);
    internal void Update(LocalProfile profile, bool idle, Action<LocalResultsReceipt, Action> enqueue, Action<Exception> log)
    {
        if (!idle || profile == null) return;
        var catchUp = profile.PendingMilestoneCatchUp;
        if (catchUp != null)
        {
            Queue(catchUp.Id, catchUp.TierRewards, () => profile.AcknowledgeMilestoneCatchUp(catchUp.Id), enqueue, log);
            return;
        }
        var season = profile.PendingSeason;
        if (season != null) Queue(SeasonRules.NoticeId(season.Id), season.TierRewards, () => profile.AcknowledgeSeason(season.Id), enqueue, log);
    }

    private void Queue(string id, List<LocalTierReward> rewards, Action acknowledge, Action<LocalResultsReceipt, Action> enqueue, Action<Exception> log)
    {
        if (!queued.Add(id)) return;
        bool completed = false;
        try
        {
            enqueue(new LocalResultsReceipt { MatchId = id, TierRewards = rewards }, () => {
                if (completed) return;
                completed = true;
                try { acknowledge(); }
                catch (Exception error) { log?.Invoke(error); }
            });
        }
        catch (Exception error) { log?.Invoke(error); }
    }
}
