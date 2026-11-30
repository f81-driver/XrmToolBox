using Formula81.XrmToolBox.Shared.XrmParts.ViewModels;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Formula81.XrmToolBox.Shared.XrmParts.Controls
{
    /// <summary>
    /// The table list shared by the tools; set its DataContext to a <see cref="TableListViewModel"/>
    /// </summary>
    public partial class TableListControl : UserControl
    {
        private TableListViewModel _tableListViewModel;

        public TableListControl()
        {
            InitializeComponent();

            DataContextChanged += TableListControl_DataContextChanged;
        }

        private void TableListControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_tableListViewModel != null)
            {
                _tableListViewModel.FilterReset -= TableListViewModel_FilterReset;
                _tableListViewModel.PropertyChanged -= TableListViewModel_PropertyChanged;
            }
            _tableListViewModel = e.NewValue as TableListViewModel;
            if (_tableListViewModel != null)
            {
                _tableListViewModel.FilterReset += TableListViewModel_FilterReset;
                _tableListViewModel.PropertyChanged += TableListViewModel_PropertyChanged;
            }
        }

        private void TableFilterInput_FilterChanged(string filter)
        {
            _tableListViewModel?.SetFilter(filter);
        }

        private void TableListViewModel_FilterReset(object sender, EventArgs e)
        {
            TableFilterInput.Clear();
        }

        private void TableListViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            var selectedEntity = _tableListViewModel?.SelectedEntity;
            if (e.PropertyName == nameof(TableListViewModel.SelectedEntity) && selectedEntity != null)
            {
                // Wait for the items to be (re)generated after a filter or source change
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => TableListBox.ScrollIntoView(selectedEntity)));
            }
        }
    }
}
