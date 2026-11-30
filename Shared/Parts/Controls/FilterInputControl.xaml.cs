using Formula81.XrmToolBox.Shared.Parts.Events;
using Formula81.XrmToolBox.Shared.Parts.Input;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Formula81.XrmToolBox.Shared.Parts.Controls
{
    public partial class FilterInputControl : UserControl
    {
        public static readonly DependencyProperty PlaceholderProperty =
            DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(FilterInputControl), new PropertyMetadata("Filter..."));

        public string Placeholder { get => (string)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }

        public static readonly DependencyProperty DelayProperty =
            DependencyProperty.Register(nameof(Delay), typeof(int), typeof(FilterInputControl), new PropertyMetadata(300));

        /// <summary>Milliseconds without typing before FilterChanged is raised; 0 raises it on every keystroke. Clearing is never delayed.</summary>
        public int Delay { get => (int)GetValue(DelayProperty); set => SetValue(DelayProperty, value); }

        public event FilterChangedEvent FilterChanged;

        private readonly DispatcherTimer _delayTimer;

        public FilterInputControl()
        {
            InitializeComponent();

            ClearFilterButton.Command = new RelayCommand(ExecuteClearFilter, CanExecuteClearFilter);
            _delayTimer = new DispatcherTimer(DispatcherPriority.Input);
            _delayTimer.Tick += DelayTimer_Tick;
        }

        public void Clear()
        {
            FilterTextBox.Clear();
        }

        internal bool CanExecuteClearFilter(object parameter)
        {
            return (FilterTextBox?.Text?.Length ?? 0) > 0;
        }

        internal void ExecuteClearFilter(object parameter)
        {
            FilterTextBox.Clear();
        }

        private void FilterTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _delayTimer.Stop();
            if (Delay <= 0 || string.IsNullOrEmpty(FilterTextBox.Text))
            {
                RaiseFilterChanged();
                return;
            }
            _delayTimer.Interval = TimeSpan.FromMilliseconds(Delay);
            _delayTimer.Start();
        }

        private void DelayTimer_Tick(object sender, EventArgs e)
        {
            _delayTimer.Stop();
            RaiseFilterChanged();
        }

        private void RaiseFilterChanged()
        {
            FilterChanged?.Invoke(FilterTextBox.Text);
        }

        private void FilterTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && FilterTextBox.Text.Length > 0)
            {
                FilterTextBox.Clear();
                e.Handled = true;
            }
        }
    }
}
