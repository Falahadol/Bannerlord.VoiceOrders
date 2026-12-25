using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Director;

public sealed class StoryPerson
{
    public StoryPerson(string id, string name, StoryRank rank, string about, StorySide side, int relation, string memory)
    {
        Id = id;
        Name = name;
        Rank = rank;
        About = about;
        Side = side;
        Relation = relation;
        Memory = memory;
    }

    public string Id { get; }

    public string Name { get; }

    public StoryRank Rank { get; }

    public string About { get; }

    public StorySide Side { get; }

    public int Relation { get; }

    public string Memory { get; }

    public string Describe()
    {
        var parts = new[] { $"{Name}: {About}. {DescribeRelation()}", Memory.Length > 0 ? Memory : "С игроком знаком, но бесед не помнит." };
        return string.Join("\n", parts.Where(part => part.Length > 0));
    }

    private string DescribeRelation() => Relation switch
    {
        <= -30 => "Ненавидит игрока.",
        <= -10 => "Недолюбливает игрока.",
        < 10 => "Относится к игроку ровно.",
        < 30 => "Расположен к игроку.",
        _ => "Близкий друг игрока."
    };
}
