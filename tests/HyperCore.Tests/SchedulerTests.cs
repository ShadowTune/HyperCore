using Xunit;

public class SchedulerTests
{
    private static readonly Guid Heavy = Guid.NewGuid(), Light = Guid.NewGuid();

    // One worker. "Heavy" queues 20 jobs, then "Light" queues 2. Returns when Light's jobs ran (1 = first).
    private static string TurnsOfLightUser(IScheduler scheduler)
    {
        var start = DateTimeOffset.UnixEpoch;
        var waiting = new Dictionary<Guid, int> { [Heavy] = 20, [Light] = 2 };
        var queuedAt = new Dictionary<Guid, DateTimeOffset> { [Heavy] = start, [Light] = start.AddSeconds(1) };
        var lastStarted = new Dictionary<Guid, DateTimeOffset>();
        var turns = new List<int>();

        for (var turn = 1; waiting.Values.Sum() > 0; turn++)
        {
            var queues = waiting.Where(w => w.Value > 0).Select(w => new OwnerQueue(w.Key, queuedAt[w.Key], 0,
                lastStarted.TryGetValue(w.Key, out var at) ? at : null)).ToList();
            var owner = scheduler.PickOwner(queues);
            waiting[owner]--;
            lastStarted[owner] = start.AddMinutes(turn);
            if (owner == Light) turns.Add(turn);
        }
        return string.Join(",", turns);
    }

    [Fact]
    public void Fifo_makes_the_later_user_wait_for_the_whole_batch() =>
        Assert.Equal("21,22", TurnsOfLightUser(new FifoScheduler()));

    [Fact]
    public void Fair_scheduling_lets_users_take_turns() =>
        Assert.Equal("2,4", TurnsOfLightUser(new FairScheduler()));

    [Fact]
    public void Fair_scheduling_prefers_the_user_with_fewer_running_jobs()
    {
        var now = DateTimeOffset.UnixEpoch;
        var picked = new FairScheduler().PickOwner(
            [new(Heavy, now, 2, null), new(Light, now.AddHours(1), 0, now)]);
        Assert.Equal(Light, picked);
    }
}
