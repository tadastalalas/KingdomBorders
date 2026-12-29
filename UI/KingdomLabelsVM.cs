using TaleWorlds.Library;

namespace KingdomBorders.UI;

public class KingdomLabelsVM : ViewModel
{
    private MBBindingList<KingdomLabelVM> _labels = [];

    [DataSourceProperty]
    public MBBindingList<KingdomLabelVM> Labels { get => _labels; set { if (value != _labels) { _labels = value; OnPropertyChangedWithValue(value, nameof(Labels)); } } }
}
