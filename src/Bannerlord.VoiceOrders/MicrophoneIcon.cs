using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.ScreenSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class MicrophoneIcon : GlobalLayer, IMicrophoneIcon
{
    private const string Movie = "VoiceOrdersMicrophone";
    private const int OrderUnderTheMessageLog = 15200;

    private readonly MicrophoneIconVM _state = new();
    private bool _isShown;

    public void Show(bool isOn)
    {
        _state.IsOn = isOn;
        if (Layer is null)
        {
            var layer = new GauntletLayer(Movie, OrderUnderTheMessageLog);
            layer.LoadMovie(Movie, _state);
            Layer = layer;
            ScreenManager.AddGlobalLayer(this, false);
            _isShown = true;
        }

        Suspend(false);
    }

    public void Hide()
    {
        if (Layer is not null)
        {
            Suspend(true);
        }
    }

    private void Suspend(bool isSuspended)
    {
        if (_isShown == isSuspended)
        {
            _isShown = !isSuspended;
            ScreenManager.SetSuspendLayer(Layer, isSuspended);
        }
    }
}
