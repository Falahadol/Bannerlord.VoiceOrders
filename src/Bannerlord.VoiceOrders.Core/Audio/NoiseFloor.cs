using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Audio;

internal sealed class NoiseFloor
{
    private const double AssumedDecibels = -50;

    private readonly Queue<double> _recent = new();
    private readonly Queue<double> _smoothed;
    private readonly int _smoothingLength;

    public NoiseFloor(int memoryLength, int smoothingLength)
    {
        _smoothed = new Queue<double>(Enumerable.Repeat(AssumedDecibels, memoryLength));
        _smoothingLength = smoothingLength;
    }

    public double Decibels { get; private set; } = AssumedDecibels;

    public void Observe(double decibels)
    {
        _recent.Enqueue(decibels);
        if (_recent.Count < _smoothingLength)
        {
            return;
        }

        _smoothed.Dequeue();
        _smoothed.Enqueue(_recent.Average());
        _recent.Dequeue();
        Decibels = _smoothed.Min();
    }
}
