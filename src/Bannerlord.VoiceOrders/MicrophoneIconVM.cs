using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

public sealed class MicrophoneIconVM : ViewModel
{
    private bool _isOn;

    [DataSourceProperty]
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (value != _isOn)
            {
                _isOn = value;
                OnPropertyChangedWithValue(value);
            }
        }
    }
}
