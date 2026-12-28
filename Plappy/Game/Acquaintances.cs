using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI.Info;

namespace Plappy.Game;

/// <summary>Your party, also a cross-world one, and your friends, by name and home world: the only other players Plappy animates in GPose. Framework thread only.</summary>
internal static unsafe class Acquaintances
{
    /// <summary>Whether this is another player who is neither in your party nor a friend.</summary>
    public static bool Stranger(Character* character)
    {
        if (character == null || character->GameObject.ObjectKind != ObjectKind.Pc)
            return false;
        var (name, world) = (character->GameObject.NameString, character->HomeWorld);
        return name.Length == 0 || !InParty(name, world) && !Friend(name, world);
    }

    private static bool InParty(string name, ushort world)
    {
        if (GroupManager.Instance() is var groups && groups != null)
            for (var i = 0; i < groups->MainGroup.MemberCount; i++)
                if (groups->MainGroup.PartyMembers[i] is var member && member.HomeWorld == world && member.NameString == name)
                    return true;
        if (!InfoProxyCrossRealm.IsCrossRealmParty())
            return false;
        for (uint i = 0; i < InfoProxyCrossRealm.GetPartyMemberCount(); i++)
            if (InfoProxyCrossRealm.GetGroupMember(i) is var member && member != null && (ushort)member->HomeWorld == world && member->NameString == name)
                return true;
        return false;
    }

    private static bool Friend(string name, ushort world)
    {
        var friends = InfoProxyFriendList.Instance();
        if (friends == null)
            return false;
        for (uint i = 0; i < friends->EntryCount; i++)
            if (friends->GetEntry(i) is var friend && friend != null && friend->HomeWorld == world && friend->NameString == name)
                return true;
        return false;
    }
}
