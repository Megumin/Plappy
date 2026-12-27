using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Plappy.Library;
using Plappy.Sync;

namespace Plappy.Game;

/// <summary>
/// Moving yourself by hand, and the places kept with an animation. Alone or as the one who started it, you are moved from where you stand; the
/// others are lined up with that spot, so they stay where they are. Someone who joined stands on a spot of the host's, so theirs is another
/// spot, which the host is told: its screen would put them back otherwise.
/// </summary>
internal sealed unsafe partial class Director
{
    // The library's animation that plays, your role in it, and the spot of the host's role when you joined.
    private (string Id, int Role, Placement Host)? entry;
    // Waits for the emote it goes on.
    private Placement? savedOffset;
    // What is on you, and whether it has to go on again: Simple Heels took it off with the emote you come back from.
    private (Vector3 Offset, float Turn)? lastOffset;
    private bool offsetAgain;
    private Placement? ownSpot;
    private Placement givenSpot;
    private bool moving;
    private (Vector3 At, float Yaw, Vector3 Offset, float Turn) movedTo;
    // In GPose: the animation as it plays there, the role of each of its people, and the spot of the first one's, whom the others are placed from.
    private (PairAnimation Animation, List<int> Order, Placement Anchor)? group;
    // In GPose: the first was moved on their own, so the others stay where they are rather than go along.
    private bool othersStay;

    private bool Joined => session is { Host: false } && stage != null;

    /// <summary>Why nobody can be moved now, or null.</summary>
    public string? MoveProblem => client.IsGPosing ? Grouped ? null : "Play an animation in GPose first. Then everyone in it can be moved here."
        : !heels.Ready ? "Moving yourself needs Simple Heels."
        : Blocked() ?? (Movable(player.At(0)) ? null : "Simple Heels can only move you in a looping emote, or while you sit or lie down.");

    /// <summary>Whether an animation plays in GPose, whose people are moved one by one instead of you with Simple Heels.</summary>
    public bool Grouped => client.IsGPosing && kind == Kind.GPose && startedOn && stage != null && group != null;

    /// <summary>Those of the animation that plays in GPose, each with their role; the first is the one the others stand by.</summary>
    public IReadOnlyList<string> GroupNames => Grouped && group is { } playing
        ? [.. stage!.People.Zip(playing.Order, (person, role) => $"{playing.Animation.Roles[role].Name}: {person.Name}")] : [];

    /// <summary>Whom of them can be moved: each on their own, and after them all together.</summary>
    public IReadOnlyList<string> MoveNames => GroupNames is { Count: > 1 } names ? [.. names, names.Count == 2 ? "Both" : "Everyone"] : GroupNames;

    /// <summary>Whether places are kept for the animation that plays in GPose.</summary>
    public bool HasSavedLineUp => group is { } playing && library.Note(playing.Animation.Id) is { Places.Count: > 0 };

    /// <summary>Where one of them is drawn; for all together, where the first is.</summary>
    public (Vector3 At, float Yaw)? DrawnInGroup(int who) =>
        Grouped && who >= 0 && who <= stage!.People.Count && Stage.Place(player.At(stage.People[who % stage.People.Count].Index), out var yaw) is { } at ? (at, yaw) : null;

    /// <summary>
    /// Has one of them drawn there, as a posing plugin would; for all together (the count of the people), the first. <see cref="Position"/> does
    /// the rest: it is their spot from now on, and only all together takes the others along.
    /// </summary>
    public void MoveInGroup(int who, Vector3 at, float yaw)
    {
        if (DrawnInGroup(who) == null)
            return;
        othersStay = who == 0 && stage!.People.Count > 1;
        var actor = &player.At(stage!.People[who % stage.People.Count].Index)->GameObject;
        // What lifts them where they are drawn, the height of their shoes as a rule, stays on: taken off for a frame, they would hop while
        // they are dragged, and the others with them.
        var stands = at - ((Vector3)actor->DrawObject->Object.Position - (Vector3)actor->Position);
        (actor->Position, actor->DefaultPosition) = (stands, stands);
        (actor->Rotation, actor->DefaultRotation) = (yaw, yaw);
        actor->DrawObject->Object.Position = at;
        actor->DrawObject->Object.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
    }

    /// <summary>Whether the animation that plays is one of your library's, so a place can be kept with it.</summary>
    public bool CanSave => startedOn && entry != null;

    /// <summary>Whether a place is kept for the way you play the animation now.</summary>
    public bool HasSaved => entry is { } playing && library.Note(playing.Id) is { } note && (Joined ? note.Spots : note.Offsets).ContainsKey(playing.Role);

    /// <summary>Where you are drawn.</summary>
    public (Vector3 At, float Yaw)? Drawn() => Stage.Place(player.At(0), out var yaw) is { } at ? (at, yaw) : null;

    private static bool Movable(Character* character) =>
        character != null && character->GameObject.DrawObject != null && character->Mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop;

    /// <summary>Has you drawn there from now on; <see cref="MoveDone"/> once you stay.</summary>
    public void MoveTo(Vector3 at, float yaw)
    {
        if (MoveProblem != null || client.IsGPosing)
            return;
        var you = player.At(0);
        Vector3 stands = you->GameObject.Position;
        var from = Joined && Host(out _) is { } host ? host : stands;
        if (Vector3.Distance(at, from) is > LineUp.Reach and var far)
            at = from + (at - from) * LineUp.Reach / far;
        var (offset, turn) = LineUp.Shift(stands, you->GameObject.Rotation, at, yaw);
        savedOffset = null;
        moving = true;
        movedTo = (at, yaw, offset, turn);
        PutOffset(offset, turn);
    }

    public void MoveDone()
    {
        if (!moving)
            return;
        moving = false;
        if (Joined && Host(out var hostYaw) is { } host)
            Stand(Placement.Between(host, hostYaw, movedTo.At, movedTo.Yaw), movedTo.Offset, movedTo.Turn);
    }

    /// <summary>Takes it back: to where you stand, or to the spot the host gave you.</summary>
    public void MoveBack()
    {
        moving = false;
        savedOffset = null;
        if (!Joined || !config.LineUp)
            TakeOffset(true);
        if (Joined && Stage.Place(player.At(0), out var yaw) is { } at)
        {
            var (offset, turn) = config.LineUp ? LineUp.Shift(player.At(0)->GameObject.Position, player.At(0)->GameObject.Rotation, at, yaw) : default;
            Stand(givenSpot, offset, turn);
        }
    }

    /// <summary>Another spot from the host's for someone who joined. The line-up goes on from the offset that is on you.</summary>
    private void Stand(Placement spot, Vector3 offset, float turn)
    {
        stage!.You!.Place = spot;
        ownSpot = spot;
        lineUp = new LineUp(offset, turn);
        (linedUp, lineUpFailed) = (false, false);
    }

    /// <summary>The spot everyone who joined is placed from.</summary>
    private Vector3? Host(out float yaw) => Stage.Anchor(player.At(stage!.People.First(person => person.Uid == session!.HostUid).Index), session!.Packet.Height, out yaw);

    /// <summary>The height your shoes give you in what you play now, which the others are told.</summary>
    private float ShoeHeight()
    {
        var you = player.At(0);
        return heels.HeightIn(you != null && you->Mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop ? (you->ModeParam, you->EmoteController.CPoseState) : null);
    }

    /// <summary>Keeps where you are now with the animation, for your role.</summary>
    public void SavePosition()
    {
        if (!CanSave || entry is not { } playing || Stage.Place(player.At(0), out var yaw) == null)
            return;
        Placement place;
        if (Joined)
            place = stage!.You!.Place.On(playing.Host);
        else
        {
            // As the game has it, so what was set with Simple Heels' own window counts too.
            var offset = LineUp.Clamp((Vector3)player.At(0)->GameObject.DrawOffset - new Vector3(0, ShoeHeight(), 0));
            place = new Placement(offset.X, offset.Y, offset.Z, LineUp.Wrap(yaw - player.At(0)->GameObject.Rotation) * 180 / MathF.PI);
        }
        library.Edit(playing.Id, note => (Joined ? note.Spots : note.Offsets)[playing.Role] = place);
        library.Save();
    }

    public void ForgetPosition()
    {
        if (entry is not { } playing)
            return;
        library.Edit(playing.Id, note => (Joined ? note.Spots : note.Offsets).Remove(playing.Role));
        library.Save();
    }

    /// <summary>Whether everyone's places can be kept now: it plays in GPose, with others, and the library still has it with these roles.</summary>
    public bool CanSaveLineUp => startedOn && group is { Order.Count: > 1 } playing && library.Find(playing.Animation.Id)?.Roles.Count == playing.Order.Count;

    /// <summary>Keeps where everyone in GPose stands now with the animation. The anchor's own place stays as it is: the others go by it.</summary>
    public void SaveLineUp()
    {
        if (!CanSaveLineUp || group is not { } playing)
            return;
        var kept = GroupSpots.Kept(playing.Anchor, stage!.People.Zip(playing.Order, (person, role) => (role, person.Place)).Skip(1));
        library.Edit(playing.Animation.Id, note =>
        {
            foreach (var (role, place) in kept)
                note.Places[role] = place;
        });
        library.Save();
    }

    /// <summary>Forgets everyone's places in GPose. While it plays there, they go back to where the animation has them.</summary>
    public void ForgetLineUp(string animation)
    {
        library.Edit(animation, note => note.Places.Clear());
        library.Save();
        if (group is not { } playing || playing.Animation.Id != animation)
            return;
        var spots = GroupSpots.Of(playing.Animation, null);
        var anchor = spots[playing.Order[0]];
        foreach (var (person, role) in stage!.People.Zip(playing.Order))
            person.Place = spots[role].From(anchor);
        group = playing with { Anchor = anchor };
    }

    private void ForgetEntry()
    {
        entry = null;
        group = null;
        savedOffset = ownSpot = null;
        givenSpot = default;
        lastOffset = null;
        moving = offsetAgain = false;
    }

    /// <summary>An animation of the library begins, alone or with you as the one who starts it.</summary>
    private void Enter(PairAnimation animation, int role)
    {
        entry = (animation.Id, role, default);
        if (library.Note(animation.Id) is { } note && note.Offsets.TryGetValue(role, out var place))
            savedOffset = place;
    }

    /// <summary>One someone else started begins, which may be in your library too.</summary>
    private void Enter(HostPacket packet, Participant you)
    {
        givenSpot = you.Place;
        if (PlayedAs.Find(library.All, packet, you.Uid) is not { } played)
            return;
        var host = played.HostPlace(packet);
        entry = (played.Animation.Id, played.Mine, host);
        // One saved with someone else starting it may be out of reach from this host, where nobody can be placed and the answer isn't read.
        if (library.Note(played.Animation.Id) is { } note && note.Spots.TryGetValue(played.Mine, out var spot) && spot.From(host) is var mine &&
            new Vector3(mine.Left, mine.Up, mine.Forward).Length() <= LineUp.Reach + .01f)
            you.Place = (ownSpot = mine).Value;
    }

    /// <summary>Puts the saved offset on once you are in the emote: Simple Heels takes it off with another one.</summary>
    private void PutSaved(Participant you)
    {
        if (savedOffset == null && !offsetAgain || you.State != Readiness.Ready || !heels.Ready || !Wanted(you) || !Movable(player.At(0)))
            return;
        offsetAgain = false;
        if (savedOffset is not { } place)
        {
            if (lastOffset is { } last)
                PutOffset(last.Offset, last.Turn);
            return;
        }
        savedOffset = null;
        PutOffset(LineUp.Clamp(new Vector3(place.Left, place.Up, place.Forward)) + new Vector3(0, ShoeHeight(), 0), place.Turn);
    }

    private void PutOffset(Vector3 offset, float turn)
    {
        lastOffset = (offset, turn);
        log.Debug($"To Simple Heels: {heels.Put(offset, turn)}");
    }

    /// <summary>Takes Plappy's offset off you, or <paramref name="any"/> there is.</summary>
    private void TakeOffset(bool any = false)
    {
        lastOffset = null;
        if (any || heels.Set)
            log.Debug($"To Simple Heels: {heels.Clear()}");
    }
}
