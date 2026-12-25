namespace Bannerlord.VoiceOrders.Core.Events;

public interface ISquads
{
    bool CanHunt(string customer, string target);

    string? SendAfter(string customer, string target, double strength);

    void Dismiss(string captain);

    void HandOver(string prisoner, string customer);

    void Release(string prisoner);
}
