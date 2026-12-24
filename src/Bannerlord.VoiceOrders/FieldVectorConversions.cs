using Bannerlord.VoiceOrders.Core.Battle;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

internal static class FieldVectorConversions
{
    public static FieldVector ToField(this Vec2 vector) => new(vector.x, vector.y);

    public static Vec2 ToGame(this FieldVector vector) => new(vector.X, vector.Y);
}
