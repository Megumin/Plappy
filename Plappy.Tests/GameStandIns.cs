using Plappy.Sync;

namespace Plappy.Game;

// What PlayQueue sees of the classes it drives, without the game: a scenario says what plays and what a start answers.

internal sealed class Participant
{
    public string Uid { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

internal sealed class Director
{
    public bool Active { get; private set; }
    public bool Started { get; private set; }
    public long StartedAt { get; private set; }
    public int Loops { get; set; }
    public int Endings { get; private set; }
    public (int Run, Ended How, Cause Cause, string Why) LastEnding { get; private set; }
    public int Run { get; private set; }
    public int Quiet { get; set; }
    public int Stops { get; private set; }
    public bool Watching { get; set; }
    public bool InGPose { get; set; }
    public bool Aside { get; set; }
    public bool QueueHidden { get; set; }
    public string Self { get; set; } = string.Empty;
    public (string Session, int Changes) QueueStamp { get; set; }
    public IReadOnlyList<QueueOf> OthersQueues { get; set; } = [];
    public IReadOnlyList<Participant> People { get; set; } = [];
    public (int Index, nint Address) Target { get; set; } = (-1, 0);
    public IReadOnlyList<QueueEntry> Told { get; private set; } = [];

    public void TellQueue(IReadOnlyList<QueueEntry> own) => Told = own;

    public (int Index, nint Address) WhoIsCopied() => Target;

    /// <summary>Another is made ready, and what played ends for it.</summary>
    public void Make()
    {
        End(Ended.Stopped);
        Active = true;
        Run++;
    }

    public void Play()
    {
        (Active, Started, StartedAt) = (true, true, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 60_000);
    }

    public void End(Ended how, string why = "", Cause cause = Cause.User)
    {
        if (!Active)
            return;
        (Active, Started, LastEnding) = (false, false, (Run, how, cause, why));
        Endings++;
    }

    public void Stop()
    {
        Stops++;
        End(Ended.Stopped);
    }
}

internal sealed class PictureJob
{
    public bool Running { get; set; }
}

internal sealed class Starter(Director director)
{
    /// <summary>What was tried, by the animations' ids.</summary>
    public List<PlayRequest> Tried { get; } = [];
    public Func<PlayRequest, Refusal?> Answer { get; set; } = _ => null;
    public Func<PlayRequest, bool> Reading { get; set; } = _ => true;
    public bool IsReady { get; set; } = true;

    public bool Here(PlayRequest request) => request.Picks != null == director.InGPose;

    public string? Waits(PlayRequest request) => Here(request) ? null : director.InGPose ? "Leave GPose first." : "Enter GPose first.";

    public bool Ready(PlayRequest request) => IsReady;

    public bool Read(PlayRequest request) => Reading(request);

    public void Refresh(PlayRequest request) { }

    public Refusal? Start(PlayRequest request)
    {
        Tried.Add(request);
        if (Answer(request) is { } refusal)
            return refusal;
        director.Make();
        return null;
    }
}
