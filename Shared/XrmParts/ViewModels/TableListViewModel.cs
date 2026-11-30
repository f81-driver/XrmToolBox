using Formula81.XrmToolBox.Shared.Core.Components;
using Formula81.XrmToolBox.Shared.Parts.Input;
using Formula81.XrmToolBox.Shared.XrmParts.Components;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace Formula81.XrmToolBox.Shared.XrmParts.ViewModels
{
    /// <summary>
    /// The table list of <see cref="Controls.TableListControl"/>: table criteria, filter, sort and favorites
    /// </summary>
    public class TableListViewModel : ObservableObject
    {
        /// <summary>Stored with the criteria in the settings; the criterion keys stored with it are the selection to return to</summary>
        public const string AllTablesKey = "all";

        public const string DisplayNameSort = "Display name";
        public const string LogicalNameSort = "Logical name";

        public static IEnumerable<string> SortOptions { get; } = new[] { DisplayNameSort, LogicalNameSort };

        public event EventHandler FilterReset;

        private readonly ITableListHost _host;
        private readonly string[] _defaultCriterionKeys;

        private ICollectionView _entitiesViewSource;
        public ICollectionView EntitiesViewSource { get => _entitiesViewSource; private set => SetValue(nameof(EntitiesViewSource), value, ref _entitiesViewSource); }

        private TableItem _selectedEntity;
        public TableItem SelectedEntity
        {
            get => _selectedEntity;
            set
            {
                if (value == _selectedEntity || value?.IsPlaceholder == true)
                {
                    return;
                }
                if (!_host.CanChangeTable())
                {
                    // Puts the list selection back once the list is done changing it
                    Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => NotifyPropertyChanged(nameof(SelectedEntity))), DispatcherPriority.Background);
                    return;
                }
                SetValue(nameof(SelectedEntity), value, ref _selectedEntity);
                _host.TableSelected(value, null);
            }
        }

        /// <summary>The kinds of tables to show, any of which a table must be</summary>
        public IReadOnlyList<TableCriterion> KindCriteria { get; }
        /// <summary>What every table shown must be</summary>
        public IReadOnlyList<TableCriterion> RequirementCriteria { get; }

        private readonly List<TableCriterion> _criteria;
        private bool _isApplyingSettings;

        /// <summary>The criteria checked before All tables was, restored when it is unchecked</summary>
        private HashSet<string> _keysBeforeAllTables = new HashSet<string>();

        private bool _isAllTables;
        /// <summary>Shows every table, with all criteria checked and locked</summary>
        public bool IsAllTables
        {
            get => _isAllTables;
            set
            {
                if (value == _isAllTables)
                {
                    return;
                }
                if (value)
                {
                    _keysBeforeAllTables = GetCheckedKeys();
                }
                SetValue(nameof(IsAllTables), value, ref _isAllTables);
                ApplyCriteria(value ? null : _keysBeforeAllTables);
                SaveCriteria();
            }
        }

        private string _criteriaText;
        public string CriteriaText { get => _criteriaText; private set => SetValue(nameof(CriteriaText), value, ref _criteriaText); }

        private string _criteriaToolTip;
        public string CriteriaToolTip { get => _criteriaToolTip; private set => SetValue(nameof(CriteriaToolTip), value, ref _criteriaToolTip); }

        /// <summary>A table navigated to while the criteria hide it, shown anyway until the criteria change</summary>
        private TableItem _revealedEntity;

        public string SortBy
        {
            get => _host.TableSortBy == LogicalNameSort ? LogicalNameSort : DisplayNameSort;
            set
            {
                _host.TableSortBy = value;
                _host.SaveTableListSettings();
                NotifyPropertyChanged(nameof(SortBy));
                ApplySort(EntitiesViewSource);
            }
        }

        private string _countText;
        public string CountText { get => _countText; private set => SetValue(nameof(CountText), value, ref _countText); }

        public IEnumerable<TableItem> Entities { get; private set; } = Enumerable.Empty<TableItem>();

        public ICommand FavorizeCommand { get; }
        public ICommand CopyCommand { get; }

        private string _filter;

        /// <param name="defaultCriterionKeys">The criteria checked when none are stored yet; <see cref="AllTablesKey"/> to show every table</param>
        public TableListViewModel(ITableListHost host, params string[] defaultCriterionKeys)
        {
            _host = host;
            _defaultCriterionKeys = defaultCriterionKeys;

            FavorizeCommand = new RelayCommand(ExecuteFavorize, CanExecuteFavorize);
            CopyCommand = new RelayCommand(ExecuteCopy, CanExecuteCopy);

            KindCriteria = new[]
            {
                new TableCriterion("custom", "Custom", "Tables created by a solution, including Microsoft solutions", false, ti => ti.IsCustom),
                new TableCriterion("system", "System", "Tables that are part of Dataverse itself", false, ti => !ti.IsCustom),
                new TableCriterion("activity", "Activity", "Activity tables, such as email, task and appointment", false, ti => ti.IsActivity)
            };
            RequirementCriteria = new[]
            {
                new TableCriterion("advancedfind", "Valid for Advanced Find", "Tables that can be queried in Advanced Find; only these can have views", true, ti => ti.IsValidForAdvancedFind),
                new TableCriterion("public", "Public", "Hide private tables, which are for internal use by Dataverse", true, ti => !ti.IsPrivate),
                new TableCriterion("audit", "Audit enabled", "Only tables with auditing enabled", true, ti => ti.IsAuditEnabled),
                // Unchecked hides them, as for deprecated tables below: letting them in is what takes a check
                new TableCriterion("intersect", "Intersect", "Show the intersect tables of many-to-many relationships", true, ti => !ti.IsIntersect, appliesWhenUnchecked: true),
                // Unchecked hides them: deprecated tables are rarely wanted, so letting them in is what takes a check
                new TableCriterion("deprecated", "Deprecated", "Show tables whose display name starts with [Deprecated] or (Deprecated)", true, ti => !ti.IsDeprecated, appliesWhenUnchecked: true)
            };
            _criteria = KindCriteria.Concat(RequirementCriteria).ToList();
            foreach (var criterion in _criteria)
            {
                criterion.PropertyChanged += Criterion_PropertyChanged;
            }
            ApplyCriteriaSettings();
        }

        private void Criterion_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_isApplyingSettings || e.PropertyName != nameof(TableCriterion.IsChecked))
            {
                return;
            }
            SaveCriteria();
            _revealedEntity = null;
            UpdateCriteriaText();
            Refresh();
        }

        private HashSet<string> GetCheckedKeys()
        {
            return new HashSet<string>(_criteria.Where(tc => tc.IsChecked).Select(tc => tc.Key));
        }

        private void SaveCriteria()
        {
            var keys = _isAllTables ? new[] { AllTablesKey }.Concat(_keysBeforeAllTables) : GetCheckedKeys();
            _host.TableCriteria = string.Join(",", keys);
            _host.SaveTableListSettings();
        }

        private void ApplyCriteriaSettings()
        {
            var tableCriteria = _host.TableCriteria;
            var keys = new HashSet<string>(tableCriteria == null ? _defaultCriterionKeys : tableCriteria.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            _isAllTables = keys.Remove(AllTablesKey);
            NotifyPropertyChanged(nameof(IsAllTables));
            _keysBeforeAllTables = _isAllTables ? keys : new HashSet<string>();
            ApplyCriteria(_isAllTables ? null : keys);
        }

        /// <param name="checkedKeys">The criteria to check, null to check and lock them all</param>
        private void ApplyCriteria(HashSet<string> checkedKeys)
        {
            _isApplyingSettings = true;
            try
            {
                foreach (var criterion in _criteria)
                {
                    criterion.IsChecked = checkedKeys?.Contains(criterion.Key) ?? true;
                    criterion.IsEnabled = checkedKeys != null;
                }
            }
            finally
            {
                _isApplyingSettings = false;
            }
            _revealedEntity = null;
            UpdateCriteriaText();
            Refresh();
        }

        private void UpdateCriteriaText()
        {
            if (_isAllTables)
            {
                CriteriaText = "All tables";
                CriteriaToolTip = "Show every table";
                return;
            }
            var checkedKinds = KindCriteria.Where(tc => tc.IsChecked).Select(tc => tc.Label).ToList();
            var checkedRequirements = RequirementCriteria.Where(tc => tc.Applies).Select(tc => tc.SummaryLabel).ToList();
            var kindsText = checkedKinds.Any() ? string.Join(", ", checkedKinds) : "Any kind";
            CriteriaText = !checkedKinds.Any() && checkedRequirements.Any() ? string.Join(", ", checkedRequirements)
                : checkedRequirements.Any() ? $"{kindsText} (+{checkedRequirements.Count})"
                : kindsText;
            CriteriaToolTip = $"Show: {kindsText}"
                + (checkedRequirements.Any() ? $"\nOnly: {string.Join(", ", checkedRequirements)}" : string.Empty);
        }

        internal bool CanExecuteFavorize(object parameter)
        {
            return parameter is TableItem tableItem && !tableItem.IsPlaceholder;
        }

        internal bool CanExecuteCopy(object parameter)
        {
            return !string.IsNullOrEmpty(parameter?.ToString());
        }

        internal void ExecuteFavorize(object parameter)
        {
            try
            {
                if (parameter is TableItem tableItem)
                {
                    _host.FavorizeTable(tableItem.LogicalName);
                    tableItem.IsFavorite = _host.IsFavoriteTable(tableItem.LogicalName);
                    _host.SaveTableListSettings();
                    Refresh();
                }
            }
            catch (Exception exception)
            {
                _host.ShowTableListError(exception, "Favorize Table");
            }
        }

        internal void ExecuteCopy(object parameter)
        {
            try
            {
                Clipboard.SetText(parameter.ToString());
            }
            catch (Exception exception)
            {
                _host.ShowTableListError(exception, "Copy");
            }
        }

        public TableItem Find(string logicalName)
        {
            return logicalName == null ? null : Entities.FirstOrDefault(ti => ti.LogicalName.Equals(logicalName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Selects a table without asking <see cref="ITableListHost.CanChangeTable"/>, showing it when the criteria or the filter hide it</summary>
        /// <param name="attributeLogicalName">A column to select in the table, passed on to the host</param>
        public void Select(TableItem tableItem, string attributeLogicalName = null)
        {
            if (tableItem == null)
            {
                return;
            }
            // A table hidden by the filter or criteria is shown anyway when navigated to, without changing the saved criteria
            if (!IsVisible(tableItem))
            {
                _filter = null;
                FilterReset?.Invoke(this, EventArgs.Empty);
                _revealedEntity = IsInCriteria(tableItem) ? null : tableItem;
                Refresh();
            }
            _selectedEntity = tableItem;
            NotifyPropertyChanged(nameof(SelectedEntity));
            _host.TableSelected(tableItem, attributeLogicalName);
        }

        public void SetEntities(IEnumerable<TableItem> entities)
        {
            Entities = entities.ToList();
            _revealedEntity = null;
            UpdateShowsFavoritesPlaceholder();
            var entitiesViewSource = new CollectionViewSource { Source = Entities.Concat(new[] { _favoritesPlaceholder }).ToList() }.View;
            entitiesViewSource.Filter = FilterEntity;
            // Favorites first, grouped under their own header
            entitiesViewSource.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TableItem.IsFavorite)));
            ApplySort(entitiesViewSource);
            EntitiesViewSource = entitiesViewSource;
            UpdateCountText();
        }

        private void ApplySort(ICollectionView entitiesViewSource)
        {
            if (entitiesViewSource == null)
            {
                return;
            }
            var sortPropertyName = SortBy == LogicalNameSort ? nameof(TableItem.LogicalName) : nameof(TableItem.DisplayName);
            using (entitiesViewSource.DeferRefresh())
            {
                entitiesViewSource.SortDescriptions.Clear();
                entitiesViewSource.SortDescriptions.Add(new SortDescription(nameof(TableItem.IsFavorite), ListSortDirection.Descending));
                entitiesViewSource.SortDescriptions.Add(new SortDescription(sortPropertyName, ListSortDirection.Ascending));
            }
        }

        public void Clear()
        {
            _selectedEntity = null;
            NotifyPropertyChanged(nameof(SelectedEntity));
            SetEntities(Enumerable.Empty<TableItem>());
        }

        public void SetFilter(string filter)
        {
            _filter = filter;
            Refresh();
        }

        /// <summary>The settings were (re)loaded for another connection</summary>
        public void NotifySettingsChanged()
        {
            NotifyPropertyChanged(nameof(SortBy));
            ApplySort(EntitiesViewSource);
            ApplyCriteriaSettings();
            Refresh();
        }

        public void Refresh()
        {
            // Before refreshing, as the filter of the view asks for it
            UpdateShowsFavoritesPlaceholder();
            EntitiesViewSource?.Refresh();
            UpdateCountText();
        }

        private void UpdateShowsFavoritesPlaceholder()
        {
            // The Favorites section stays, empty, while there are favorites but all of them are hidden
            _showsFavoritesPlaceholder = Entities.Any(ti => ti.IsFavorite) && !Entities.Any(ti => ti.IsFavorite && IsVisible(ti));
        }

        private void UpdateCountText()
        {
            var visibleCount = Entities.Count(IsVisible);
            var totalCount = Entities.Count();
            CountText = visibleCount == totalCount ? $"{totalCount} tables" : $"{visibleCount} of {totalCount} tables";

            // Favorites follow the criteria like any table, so tell how many of them are hidden
            var hiddenEntities = Entities.Where(ti => !IsVisible(ti)).ToList();
            HiddenFavoriteCount = hiddenEntities.Count(ti => ti.IsFavorite);
            HiddenTableCount = hiddenEntities.Count(ti => !ti.IsFavorite);
            HiddenFavoritesToolTip = HiddenFavoriteCount == 1 ? "1 favorite table is hidden by the table criteria or the search"
                : $"{HiddenFavoriteCount} favorite tables are hidden by the table criteria or the search";
            HiddenTablesToolTip = HiddenTableCount == 1 ? "1 table is hidden by the table criteria or the search"
                : $"{HiddenTableCount} tables are hidden by the table criteria or the search";
        }

        private readonly TableItem _favoritesPlaceholder = TableItem.CreateFavoritesPlaceholder();
        private bool _showsFavoritesPlaceholder;

        private int _hiddenTableCount;
        /// <summary>Tables other than favorites hidden by the criteria or the search</summary>
        public int HiddenTableCount { get => _hiddenTableCount; private set => SetValue(nameof(HiddenTableCount), value, ref _hiddenTableCount); }

        private string _hiddenTablesToolTip;
        public string HiddenTablesToolTip { get => _hiddenTablesToolTip; private set => SetValue(nameof(HiddenTablesToolTip), value, ref _hiddenTablesToolTip); }

        private int _hiddenFavoriteCount;
        public int HiddenFavoriteCount { get => _hiddenFavoriteCount; private set => SetValue(nameof(HiddenFavoriteCount), value, ref _hiddenFavoriteCount); }

        private string _hiddenFavoritesToolTip;
        public string HiddenFavoritesToolTip { get => _hiddenFavoritesToolTip; private set => SetValue(nameof(HiddenFavoritesToolTip), value, ref _hiddenFavoritesToolTip); }

        private bool FilterEntity(object obj)
        {
            return obj is TableItem tableItem && (tableItem.IsPlaceholder ? _showsFavoritesPlaceholder : IsVisible(tableItem));
        }

        private bool IsVisible(TableItem tableItem)
        {
            return (tableItem == _revealedEntity || IsInCriteria(tableItem)) && IsMatch(tableItem);
        }

        private bool IsInCriteria(TableItem tableItem)
        {
            // All criteria checked would still apply the requirements, so All tables skips the criteria instead
            if (_isAllTables)
            {
                return true;
            }
            var checkedKinds = KindCriteria.Where(tc => tc.IsChecked).ToList();
            return (!checkedKinds.Any() || checkedKinds.Any(tc => tc.IsMatch(tableItem)))
                && RequirementCriteria.Where(tc => tc.Applies).All(tc => tc.IsMatch(tableItem));
        }

        private bool IsMatch(TableItem tableItem)
        {
            return string.IsNullOrEmpty(_filter)
                || Contains(tableItem.DisplayName, _filter)
                || Contains(tableItem.LogicalName, _filter)
                || Contains(tableItem.SchemaName, _filter)
                || tableItem.ObjectTypeCode?.ToString() == _filter;
        }

        private static bool Contains(string value, string filter)
        {
            return value?.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
