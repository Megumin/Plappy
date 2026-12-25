using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace Plappy.Game;

/// <summary>Where a GPose actor that isn't Plappy's was before an animation moved it: by the game's account, and as it was drawn.</summary>
internal sealed unsafe record ActorPlace(Vector3 At, Vector3 DefaultAt, float Rotation, float DefaultRotation, Vector3 Offset, Vector3 DrawnAt, Quaternion Drawn)
{
    /// <summary>Of an actor that is drawn.</summary>
    public static ActorPlace Of(Character* character)
    {
        var actor = &character->GameObject;
        return new ActorPlace(actor->Position, actor->DefaultPosition, actor->Rotation, actor->DefaultRotation, actor->DrawOffset, actor->DrawObject->Object.Position,
            actor->DrawObject->Object.Rotation);
    }

    public void PutBack(Character* character)
    {
        var actor = &character->GameObject;
        actor->DrawOffset = Offset;
        actor->Position = At;
        actor->DefaultPosition = DefaultAt;
        actor->Rotation = Rotation;
        actor->DefaultRotation = DefaultRotation;
        if (actor->DrawObject == null)
            return;
        actor->DrawObject->Object.Position = DrawnAt;
        actor->DrawObject->Object.Rotation = Drawn;
    }
}
