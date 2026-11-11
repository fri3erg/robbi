using System.ComponentModel;

namespace AsteTarisio.Ui
{
    /// <summary>One line of the lot list in the main window.</summary>
    public class LotRow : INotifyPropertyChanged
    {
        private bool _selected;

        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
            }
        }

        public int Lot { get; set; }
        public string Description { get; set; }
        public int Bids { get; set; }
        public string Price { get; set; }
        public int Photos { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
