using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Shooting;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class FormationShooters : IShooters
{
    private readonly Formation _formation;

    public FormationShooters(Formation formation) => _formation = formation;

    public int Count => Shooters().Count(shooter => shooter.CanShoot);

    public int CountReady(float now) => Shooters().Count(shooter => shooter.CanShoot && shooter.Hand.IsReady(now));

    public bool AreAboutToShoot(float now) => Shooters().Any(shooter => shooter.CanShoot && shooter.Hand.IsAboutToShoot(now));

    public void Aim() => ForEach(shooter => shooter.Hand.Aim());

    public void Shoot(float now) => ForEach(shooter => shooter.Hand.Shoot(now));

    public void ShootAtWill() => ForEach(shooter => shooter.Hand.ShootAtWill());

    private void ForEach(Action<ShooterComponent> act)
    {
        foreach (var shooter in Shooters())
        {
            shooter.Serve(_formation);
            act(shooter);
        }
    }

    private IReadOnlyList<ShooterComponent> Shooters()
    {
        var shooters = new List<ShooterComponent>();
        _formation.ApplyActionOnEachUnit(agent =>
        {
            if (agent.IsAIControlled && agent.HasRangedWeapon(true))
            {
                shooters.Add(ShooterComponent.Of(agent));
            }
        });
        return shooters;
    }
}
