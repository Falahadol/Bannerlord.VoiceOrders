namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkOption
{
    public TalkOption(string id, AnswerOption answer, TalkOption? door = null)
    {
        Id = id;
        Answer = answer;
        Door = door;
    }

    public string Id { get; }

    public AnswerOption Answer { get; }

    public TalkOption? Door { get; }

    public TalkOption BehindDoor(TalkOption door) => new(Id, Answer, door);
}
