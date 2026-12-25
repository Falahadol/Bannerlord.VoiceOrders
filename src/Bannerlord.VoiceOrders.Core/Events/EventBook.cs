using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Events;

public sealed class EventBook
{
    public GrudgeBook Grudges { get; private set; } = new(Enumerable.Empty<Grudge>());

    public Contract? Contract { get; internal set; }

    public double? LastContractDay { get; internal set; }

    public MapMark? Mark { get; internal set; }

    public Bounty? Bounty { get; internal set; }

    public double? LastBountyEnd { get; internal set; }

    public double? PlayerBeatenOn { get; internal set; }

    public List<string> Leaving { get; } = new();

    public Dictionary<string, double> Customers { get; } = new();

    public List<Offer> Offers { get; } = new();

    public List<Secret> Secrets { get; } = new();

    public List<Captive> Captives { get; } = new();

    public string Write() => JsonConvert.SerializeObject(new Page
    {
        Grudges = Grudges.All.ToList(),
        Contract = Contract,
        LastContractDay = LastContractDay,
        Mark = Mark,
        Bounty = Bounty,
        LastBountyEnd = LastBountyEnd,
        PlayerBeatenOn = PlayerBeatenOn,
        Leaving = Leaving,
        Customers = Customers,
        Offers = Offers,
        Secrets = Secrets,
        Captives = Captives
    });

    public static EventBook Read(string text)
    {
        var page = JsonConvert.DeserializeObject<Page>(text) ?? throw new JsonSerializationException("The book of events is empty.");
        var book = new EventBook
        {
            Grudges = new GrudgeBook(page.Grudges),
            Contract = page.Contract,
            LastContractDay = page.LastContractDay,
            Mark = page.Mark,
            Bounty = page.Bounty,
            LastBountyEnd = page.LastBountyEnd,
            PlayerBeatenOn = page.PlayerBeatenOn
        };
        foreach (var customer in page.Customers)
        {
            book.Customers.Add(customer.Key, customer.Value);
        }

        book.Leaving.AddRange(page.Leaving);
        book.Offers.AddRange(page.Offers);
        book.Secrets.AddRange(page.Secrets);
        book.Captives.AddRange(page.Captives);
        return book;
    }

    private sealed class Page
    {
        [JsonProperty("grudges")]
        public List<Grudge> Grudges { get; set; } = new();

        [JsonProperty("contract")]
        public Contract? Contract { get; set; }

        [JsonProperty("lastContractDay")]
        public double? LastContractDay { get; set; }

        [JsonProperty("mark")]
        public MapMark? Mark { get; set; }

        [JsonProperty("bounty")]
        public Bounty? Bounty { get; set; }

        [JsonProperty("lastBountyEnd")]
        public double? LastBountyEnd { get; set; }

        [JsonProperty("playerBeatenOn")]
        public double? PlayerBeatenOn { get; set; }

        [JsonProperty("leaving")]
        public List<string> Leaving { get; set; } = new();

        [JsonProperty("customers")]
        public Dictionary<string, double> Customers { get; set; } = new();

        [JsonProperty("offers")]
        public List<Offer> Offers { get; set; } = new();

        [JsonProperty("secrets")]
        public List<Secret> Secrets { get; set; } = new();

        [JsonProperty("captives")]
        public List<Captive> Captives { get; set; } = new();
    }
}
