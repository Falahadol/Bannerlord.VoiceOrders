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

    public ShootersState Aim(float now)
    {
        var (count, ready, areAboutToShoot) = (0, 0, false);
        ForEach(shooter =>
        {
            shooter.Hand.Aim();
            if (shooter.CanShoot)
            {
                count++;
                ready += shooter.Hand.IsReady(now) ? 1 : 0;
                areAboutToShoot |= shooter.Hand.IsAboutToShoot(now);
            }
        });
        return new ShootersState(count, ready, areAboutToShoot);
    }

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
